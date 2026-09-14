#!/usr/bin/env python3
import argparse
import json
import shutil
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path

SYSTEM_PROMPT = (
    "Sen Nebim planner modelisin. Kullanicinin dogal dildeki sorusunu, verilen sema "
    "baglamina uygun gecerli bir plan JSON'una cevirirsin. Sadece JSON dondur; "
    "aciklama, markdown veya kod bloğu ekleme."
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Nebim planner dataset trainer bootstrap")
    parser.add_argument("--dataset", required=True, help="Input JSONL dataset path")
    parser.add_argument("--company", required=True, help="Company id")
    parser.add_argument(
        "--output-dir",
        default="App_Data/nebim-planner-training/models",
        help="Training artifact output directory",
    )
    parser.add_argument(
        "--base-model",
        default="qwen2.5:7b",
        help="Ollama base model the planner model is derived from",
    )
    parser.add_argument(
        "--ollama-model",
        default="nebim-planner:latest",
        help="Name of the Ollama model to create",
    )
    parser.add_argument(
        "--max-examples",
        type=int,
        default=12,
        help="Maximum few-shot examples embedded into the Modelfile",
    )
    parser.add_argument(
        "--max-example-chars",
        type=int,
        default=2000,
        help="Maximum characters per embedded example message",
    )
    parser.add_argument(
        "--skip-ollama",
        action="store_true",
        help="Only generate the Modelfile, do not run 'ollama create'",
    )
    return parser.parse_args()


def load_jsonl(path: Path) -> list[dict]:
    rows: list[dict] = []
    with path.open("r", encoding="utf-8-sig") as f:
        for idx, line in enumerate(f, start=1):
            line = line.strip()
            if not line:
                continue
            try:
                rows.append(json.loads(line))
            except json.JSONDecodeError as ex:
                print(f"[WARN] Invalid JSONL line {idx}: {ex}")
    return rows


def write_jsonl(path: Path, items: list[dict]) -> None:
    with path.open("w", encoding="utf-8") as f:
        for item in items:
            f.write(json.dumps(item, ensure_ascii=False) + "\n")


def quote_modelfile_value(value: str) -> str:
    """Wrap a message body in a Modelfile triple-quoted literal safely."""
    return '"""' + value.replace('"""', '"" "') + '"""'


def select_examples(rows: list[dict], max_examples: int, max_chars: int) -> list[tuple[str, str]]:
    """Pick the shortest user/assistant pairs so the Modelfile context stays small."""
    pairs: list[tuple[str, str]] = []
    for row in rows:
        messages = row.get("messages") or []
        user = next((m.get("content") for m in messages if m.get("role") == "user"), None)
        assistant = next((m.get("content") for m in messages if m.get("role") == "assistant"), None)
        if not user or not assistant:
            continue
        if len(user) > max_chars or len(assistant) > max_chars:
            continue
        pairs.append((user.strip(), assistant.strip()))

    pairs.sort(key=lambda p: len(p[0]) + len(p[1]))
    return pairs[:max_examples]


def write_modelfile(path: Path, base_model: str, examples: list[tuple[str, str]]) -> None:
    lines = [f"FROM {base_model}", "", "PARAMETER temperature 0", "PARAMETER top_p 0.1", ""]
    lines.append(f"SYSTEM {quote_modelfile_value(SYSTEM_PROMPT)}")
    lines.append("")

    for user, assistant in examples:
        lines.append(f"MESSAGE user {quote_modelfile_value(user)}")
        lines.append(f"MESSAGE assistant {quote_modelfile_value(assistant)}")
        lines.append("")

    path.write_text("\n".join(lines), encoding="utf-8")


def create_ollama_model(model_name: str, modelfile_path: Path) -> tuple[int, str]:
    executable = shutil.which("ollama")
    if executable is None:
        return 1, "[ERROR] 'ollama' executable not found on PATH."

    try:
        completed = subprocess.run(
            [executable, "create", model_name, "-f", str(modelfile_path)],
            capture_output=True,
            text=True,
            timeout=900,
            check=False,
        )
    except subprocess.TimeoutExpired:
        return 1, "[ERROR] 'ollama create' timed out after 900 seconds."

    return completed.returncode, (completed.stdout or "") + (completed.stderr or "")


def main() -> int:
    args = parse_args()

    dataset_path = Path(args.dataset)
    if not dataset_path.is_file():
        print(f"[ERROR] Dataset not found: {dataset_path}")
        return 2

    rows = load_jsonl(dataset_path)
    if not rows:
        print("[ERROR] Dataset has no valid samples.")
        return 3

    timestamp = datetime.now(timezone.utc).strftime("%Y%m%d%H%M%S")
    out_root = Path(args.output_dir)
    run_dir = out_root / f"{args.company}_{timestamp}"
    run_dir.mkdir(parents=True, exist_ok=True)

    val_size = max(1, int(len(rows) * 0.05)) if len(rows) > 20 else 1
    train_rows = rows[:-val_size] if len(rows) > val_size else rows
    val_rows = rows[-val_size:] if len(rows) > val_size else rows[:1]

    train_path = run_dir / "train.jsonl"
    val_path = run_dir / "val.jsonl"
    write_jsonl(train_path, train_rows)
    write_jsonl(val_path, val_rows)

    examples = select_examples(train_rows, args.max_examples, args.max_example_chars)
    modelfile_path = run_dir / "Modelfile"
    write_modelfile(modelfile_path, args.base_model, examples)

    ollama_exit_code: int | None = None
    ollama_output = ""
    if not args.skip_ollama:
        ollama_exit_code, ollama_output = create_ollama_model(args.ollama_model, modelfile_path)
        print(ollama_output)

    metadata = {
        "companyId": args.company,
        "sourceDataset": str(dataset_path),
        "baseModel": args.base_model,
        "ollamaModel": args.ollama_model,
        "modelfilePath": str(modelfile_path),
        "embeddedExamples": len(examples),
        "trainSamples": len(train_rows),
        "valSamples": len(val_rows),
        "ollamaExitCode": ollama_exit_code,
        "createdUtc": datetime.now(timezone.utc).isoformat(),
        "note": "Few-shot Modelfile pipeline. Replace with a LoRA fine-tune for weight-level training.",
    }

    metadata_path = run_dir / "metadata.json"
    metadata_path.write_text(json.dumps(metadata, indent=2, ensure_ascii=False), encoding="utf-8")

    print("[OK] Training bootstrap completed.")
    print(f"[OK] Run directory: {run_dir}")
    print(f"[OK] Train samples: {len(train_rows)}")
    print(f"[OK] Val samples: {len(val_rows)}")
    print(f"[OK] Embedded examples: {len(examples)}")
    print(f"[OK] Modelfile: {modelfile_path}")

    if args.skip_ollama:
        print("[WARN] 'ollama create' skipped by request.")
        return 0

    if ollama_exit_code != 0:
        print("[ERROR] 'ollama create' failed.")
        return 4

    print(f"[OK] Ollama model created: {args.ollama_model}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
