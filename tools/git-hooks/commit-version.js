// commit-msg hook'unun gövdesi: commit mesajının başına API sürümünü ve build tarihini ekler
// (Presentation/Api/version.json), örn. "v1.0.0.12 (22.10.2026 10:46) - fix". Mesaj boşsa yalnız sürüm yazılır; böylece
// açıklama yazmadan atılan commit'te (`git commit --allow-empty-message -m ""`) de sürüm görünür.
// Mesaj zaten sürümle başlıyorsa (amend, rebase, cherry-pick) ya da fixup! / squash! / amend! commit'iyse dokunulmaz.
// Hata olursa commit engellenmez, mesaj olduğu gibi kalır. (Client reposundaki tools/git-hooks ile aynı kurallar.)
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');

const ROOT = path.join(__dirname, '..', '..');
const VERSION_FILE = path.join(ROOT, 'Presentation', 'Api', 'version.json');
const VERSION_TAG_PATTERN = /^v\d+(?:\.\d+){3}(?:\s|$)/;
const AUTOSQUASH_PATTERN = /^(?:fixup|squash|amend)! /;
// `git commit -v` mesajın altına diff ekler; bu satırdan sonrası mesaja girmez
const SCISSORS_PATTERN = / -+ >8 -+$/;

// version.json: { "Major": 1, "Minor": 0, "Patch": 0, "Build": 12, "BuildDate": "22.10.2026 10:46" }
function readVersionTag() {
  const version = JSON.parse(fs.readFileSync(VERSION_FILE, 'utf8').replace(/^﻿/, ''));
  const parts = [version.Major, version.Minor, version.Patch, version.Build];
  if (!parts.every((part) => Number.isInteger(part))) throw new Error(`Sürüm okunamadı: ${VERSION_FILE}`);

  const tag = `v${parts.join('.')}`;
  return version.BuildDate ? `${tag} (${version.BuildDate})` : tag;
}

function readCommentChar() {
  try {
    const value = execFileSync('git', ['config', '--get', 'core.commentChar'], { encoding: 'utf8' }).trim();
    return value && value !== 'auto' ? value : '#';
  } catch {
    return '#';
  }
}

// Editörde açılan mesajdaki git açıklama satırları ("# Please enter...", "#\tmodified: ...") mesaja girmez.
// "#123 düzeltildi" gibi satırlar açıklama sayılmaz.
function isCommentLine(line, commentChar) {
  return line.startsWith(commentChar) && /^\s?$/.test(line.charAt(commentChar.length));
}

function addVersionTag(message, tag, commentChar) {
  const lines = message.split('\n');
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i].replace(/\r$/, '');
    if (line.startsWith(commentChar) && SCISSORS_PATTERN.test(line)) break;
    if (line.trim() === '' || isCommentLine(line, commentChar)) continue;

    if (VERSION_TAG_PATTERN.test(line) || AUTOSQUASH_PATTERN.test(line)) return message;
    lines[i] = `${tag} - ${lines[i]}`;
    return lines.join('\n');
  }
  return `${tag}\n${message}`;
}

const messageFile = process.argv[2];
try {
  const message = fs.readFileSync(messageFile, 'utf8');
  const updated = addVersionTag(message, readVersionTag(), readCommentChar());
  if (updated !== message) fs.writeFileSync(messageFile, updated, 'utf8');
} catch (error) {
  console.warn(`[commit-msg] Sürüm commit mesajına eklenemedi: ${error.message}`);
}
