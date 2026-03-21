<?php

declare(strict_types=1);

namespace Plexorin\AI;

use OpenAI\Responses\Responses\CreateResponse;
use Plexorin\AI\Agents\Base\AgentBase;
use Plexorin\AI\FunctionTools\FunctionToolBase;
use Plexorin\Models\ErrorModel;
use Plexorin\Shared\Logger;

final class Runner
{
    public const string META_PRETEXT = 'Never exceed 1000 characters. Message: ';

    public function __construct(
        private readonly AgentBase $agent,
        private readonly int $maxToolRounds = 5,
        private readonly ?History $historyService = null,
    ) {
        if ($this->maxToolRounds < 1) {
            throw new \InvalidArgumentException('maxToolRounds must be at least 1.');
        }
    }

    /**
     * Runs the full agent flow:
     * - history
     * - reply
     * - execute function tools (if any)
     * - continue
     * - repeat until no function calls or max round limit is reached
     */
    public function run(string $userMessage, array $metadata = [], array $runtimeContext = []): CreateResponse
    {
        $historyContext = $this->resolveHistoryContext($runtimeContext);
        $historyService = $this->resolveHistoryService($runtimeContext);

        $initialInput = $userMessage;

        if ($historyContext !== null && $historyService !== null) {
            $historyMessages = $historyService->buildHistoryMessages(
                userID: $historyContext['user_id'],
                conversationID: $historyContext['conversation_id'],
                assistantID: $historyContext['assistant_id'] ?? null,
                limit: (int) ($runtimeContext['historyLimit'] ?? 30),
            );

            if ($historyMessages instanceof ErrorModel) {
                Logger::error([
                    'error' => $historyMessages->getMessage(),
                    'context' => $historyContext,
                ], 'AI_RUNNER_HISTORY_BUILD');
            } else {
                $initialInput = $historyMessages;
                $initialInput[] = [
                    'role' => 'user',
                    'content' => $userMessage,
                ];
            }

            // Save current user message after history load so we don't duplicate it in the same request input
            $saveUserResult = $historyService->saveMessage(
                userID: $historyContext['user_id'],
                conversationID: $historyContext['conversation_id'],
                role: 'user',
                message: str_replace(self::META_PRETEXT, '', $userMessage),
                model: $this->agent->getModel(),
                source: (string) ($runtimeContext['historyUserSource'] ?? 'user'),
                assistantID: $historyContext['assistant_id'] ?? null
            );

            if ($saveUserResult instanceof ErrorModel) {
                Logger::error([
                    'error' => $saveUserResult->getMessage(),
                    'context' => $historyContext,
                ], 'AI_RUNNER_HISTORY_SAVE_USER');
            }
        }

        $response = $this->agent->reply($initialInput, $metadata);

        $this->saveAssistantResponseToHistory(
            response: $response,
            runtimeContext: $runtimeContext,
            historyService: $historyService,
            historyContext: $historyContext
        );

        for ($round = 1; $round <= $this->maxToolRounds; $round++) {
            $functionCalls = $this->extractFunctionCalls($response);

            if (empty($functionCalls)) {
                return $response;
            }

            $toolOutputs = $this->executeFunctionCalls(
                functionCalls: $functionCalls,
                runtimeContext: $runtimeContext,
                historyService: $historyService,
                historyContext: $historyContext
            );

            if (empty($toolOutputs)) {
                return $response;
            }

            // Get response after run the tools. If max tool rounds reached, dont add tools anymore to get final response.
            $response = $this->agent->continue(
                inputItems: $toolOutputs,
                previousResponseId: (string) $response->id,
                metadata: $metadata,
                withTools: $round < $this->maxToolRounds
            );

            $this->saveAssistantResponseToHistory(
                response: $response,
                runtimeContext: $runtimeContext,
                historyService: $historyService,
                historyContext: $historyContext
            );
        }

        return $response;
    }

    private function saveAssistantResponseToHistory(
        CreateResponse $response,
        array $runtimeContext,
        ?History $historyService,
        ?array $historyContext
    ): void {
        if ($historyService === null || $historyContext === null) {
            return;
        }

        $assistantText = $this->extractAssistantText($response);
        if ($assistantText === '') {
            return;
        }

        $usage = $this->extractUsage($response);

        $saveResult = $historyService->saveMessage(
            userID: $historyContext['user_id'],
            conversationID: $historyContext['conversation_id'],
            role: 'assistant',
            message: $assistantText,
            model: $this->agent->getModel(),
            source: (string) ($runtimeContext['historyAssistantSource'] ?? 'ai_runner'),
            assistantID: $historyContext['assistant_id'] ?? null,
            responseID: (string) ($response->id ?? ''),
            inputTokens: $usage['input_tokens'] ?? null,
            outputTokens: $usage['output_tokens'] ?? null,
            totalTokens: $usage['total_tokens'] ?? null
        );

        if ($saveResult instanceof ErrorModel) {
            Logger::error([
                'error' => $saveResult->getMessage(),
                'context' => $historyContext,
                'response_id' => (string) ($response->id ?? ''),
            ], 'AI_RUNNER_HISTORY_SAVE_ASSISTANT');
        }
    }

    /**
     * @return array<int, object>
     */
    private function extractFunctionCalls(CreateResponse $response): array
    {
        $calls = [];

        foreach (($response->output ?? []) as $item) {
            if (($item->type ?? null) === 'function_call') {
                $calls[] = $item;
            }
        }

        return $calls;
    }

    /**
     * Executes all function calls returned by the model and converts them
     * into function_call_output items for the next Responses API call.
     *
     * @param array<int, object> $functionCalls
     * @return array<int, array<string, mixed>>
     */
    private function executeFunctionCalls(array $functionCalls, array $runtimeContext, ?History $historyService, ?array $historyContext): array
    {
        $toolMap = $this->buildToolMap();
        $toolOutputs = [];

        foreach ($functionCalls as $call) {
            $toolName = (string) ($call->name ?? '');
            $callId = (string) ($call->callId ?? $call->call_id ?? '');
            $rawArguments = $call->arguments ?? null;

            if ($toolName === '' || $callId === '') {
                continue;
            }

            $serializedArguments = $this->encodeFunctionCallArguments($rawArguments);
            $this->saveFunctionCallToHistory(
                historyService: $historyService,
                historyContext: $historyContext,
                runtimeContext: $runtimeContext,
                toolName: $toolName,
                callId: $callId,
                rawArguments: $serializedArguments
            );

            if (!isset($toolMap[$toolName])) {
                $errorOutput = [
                    'ok' => false,
                    'error' => "Unknown tool: {$toolName}",
                ];

                $toolOutputs[] = $this->buildFunctionCallOutput($callId, $errorOutput);

                $this->saveToolOutputToHistory(
                    historyService: $historyService,
                    historyContext: $historyContext,
                    runtimeContext: $runtimeContext,
                    toolName: $toolName,
                    callId: $callId,
                    rawArgs: is_object($rawArguments) ? (array) $rawArguments : $rawArguments,
                    result: $errorOutput
                );

                continue;
            }

            $tool = $toolMap[$toolName];

            try {
                $parsedInput = is_object($rawArguments) ? (array) $rawArguments : $rawArguments;
                $args = $tool->parseArguments($parsedInput);
                $result = $tool->run($args, $runtimeContext);

                $toolOutputs[] = $this->buildFunctionCallOutput($callId, $result);

                $this->saveToolOutputToHistory(
                    historyService: $historyService,
                    historyContext: $historyContext,
                    runtimeContext: $runtimeContext,
                    toolName: $toolName,
                    callId: $callId,
                    rawArgs: $args,
                    result: $result
                );
            } catch (\Throwable $e) {
                Logger::error([
                    'error' => 'Tool execution failed: ' . $e->getMessage(),
                    'tool_name' => $toolName,
                ], 'AI_RUNNER');

                $errorOutput = [
                    'ok' => false,
                    'error' => 'Tool execution failed.',
                    'tool' => $toolName,
                ];

                $toolOutputs[] = $this->buildFunctionCallOutput($callId, $errorOutput);

                $this->saveToolOutputToHistory(
                    historyService: $historyService,
                    historyContext: $historyContext,
                    runtimeContext: $runtimeContext,
                    toolName: $toolName,
                    callId: $callId,
                    rawArgs: is_object($rawArguments) ? (array) $rawArguments : $rawArguments,
                    result: $errorOutput
                );
            }
        }

        return $toolOutputs;
    }

    private function saveFunctionCallToHistory(
        ?History $historyService,
        ?array $historyContext,
        array $runtimeContext,
        string $toolName,
        string $callId,
        string $rawArguments
    ): void {
        if ($historyService === null || $historyContext === null) {
            return;
        }

        $toolCallSource = (string) ($runtimeContext['historyToolCallSource'] ?? 'tool_call');

        $saveResult = $historyService->saveMessage(
            userID: $historyContext['user_id'],
            conversationID: $historyContext['conversation_id'],
            role: 'function_call',
            message: $rawArguments,
            model: $this->agent->getModel(),
            source: $toolCallSource,
            assistantID: $historyContext['assistant_id'] ?? null,
            toolCallID: $callId,
            toolName: $toolName,
            toolArgs: $rawArguments
        );

        if ($saveResult instanceof ErrorModel) {
            Logger::error([
                'error' => $saveResult->getMessage(),
                'tool_name' => $toolName,
                'tool_call_id' => $callId,
                'context' => $historyContext,
            ], 'AI_RUNNER_HISTORY_SAVE_TOOL_CALL');
        }
    }

    private function saveToolOutputToHistory(
        ?History $historyService,
        ?array $historyContext,
        array $runtimeContext,
        string $toolName,
        string $callId,
        array|string|null $rawArgs,
        mixed $result
    ): void {
        if ($historyService === null || $historyContext === null) {
            return;
        }

        $encodedOutput = $this->encodeOutput($result);

        $saveResult = $historyService->saveMessage(
            userID: $historyContext['user_id'],
            conversationID: $historyContext['conversation_id'],
            role: 'function_call_output',
            message: $encodedOutput,
            model: $this->agent->getModel(),
            source: (string) ($runtimeContext['historyToolSource'] ?? 'tool_output'),
            assistantID: $historyContext['assistant_id'] ?? null,
            toolCallID: $callId,
            toolName: $toolName,
            toolArgs: $rawArgs
        );

        if ($saveResult instanceof ErrorModel) {
            Logger::error([
                'error' => $saveResult->getMessage(),
                'tool_name' => $toolName,
                'tool_call_id' => $callId,
                'context' => $historyContext,
            ], 'AI_RUNNER_HISTORY_SAVE_TOOL_OUTPUT');
        }
    }


    /**
     * @return array<string, FunctionToolBase>
     */
    private function buildToolMap(): array
    {
        $map = [];

        foreach ($this->agent->getToolInstances() as $tool) {
            if (!$tool instanceof FunctionToolBase) {
                continue;
            }

            $toolName = (string) ($tool->toArray()['name'] ?? '');

            if ($toolName === '') {
                continue;
            }

            $map[$toolName] = $tool;
        }

        return $map;
    }

    private function buildFunctionCallOutput(string $callId, mixed $result): array
    {
        return [
            'type' => 'function_call_output',
            'call_id' => $callId,
            'output' => $this->encodeOutput($result),
        ];
    }

    private function encodeFunctionCallArguments(mixed $rawArguments): string
    {
        if (is_string($rawArguments)) {
            $trimmed = trim($rawArguments);
            if ($trimmed !== '') {
                $decoded = json_decode($trimmed, true);
                if (json_last_error() === JSON_ERROR_NONE) {
                    $normalized = json_encode($decoded, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
                    if ($normalized !== false) {
                        return $normalized;
                    }
                }
            }
        }

        if (is_object($rawArguments)) {
            $rawArguments = (array) $rawArguments;
        }

        if (is_array($rawArguments)) {
            $json = json_encode($rawArguments, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
            if ($json !== false) {
                return $json;
            }
        }

        return '{}';
    }

    private function encodeOutput(mixed $result): string
    {
        if (is_string($result)) {
            return $result;
        }

        $json = json_encode($result, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);

        if ($json === false) {
            return '{"ok":false,"error":"Failed to encode tool output."}';
        }

        return $json;
    }

    private function resolveHistoryService(array $runtimeContext): ?History
    {
        if (($runtimeContext['historyService'] ?? null) instanceof History) {
            return $runtimeContext['historyService'];
        }

        return $this->historyService ?? new History();
    }

    private function resolveHistoryContext(array $runtimeContext): ?array
    {
        $userId = isset($runtimeContext['userID']) ? (int) $runtimeContext['userID'] : 0;
        $conversationId = isset($runtimeContext['conversationID']) ? (int) $runtimeContext['conversationID'] : 0;

        if ($userId <= 0 || $conversationId <= 0) {
            return null;
        }

        $assistantId = isset($runtimeContext['assistantID']) ? (int) $runtimeContext['assistantID'] : 0;

        return [
            'user_id' => $userId,
            'conversation_id' => $conversationId,
            'assistant_id' => $assistantId > 0 ? $assistantId : null,
        ];
    }

    private function extractAssistantText(CreateResponse $response): string
    {
        $parts = [];

        foreach (($response->output ?? []) as $item) {
            if (($item->type ?? null) !== 'message' || ($item->role ?? null) !== 'assistant') {
                continue;
            }

            foreach (($item->content ?? []) as $contentItem) {
                $type = (string) ($contentItem->type ?? '');

                if ($type === 'output_text' || $type === 'text') {
                    $text = (string) ($contentItem->text ?? '');
                    if ($text !== '') {
                        $parts[] = $text;
                    }
                }
            }
        }

        if (!empty($parts)) {
            return trim(implode("\n", $parts));
        }

        return trim((string) ($response->outputText ?? $response->output_text ?? ''));
    }

    /**
     * @return array{input_tokens?: int, output_tokens?: int, total_tokens?: int}
     */
    private function extractUsage(CreateResponse $response): array
    {
        $usage = $response->usage ?? null;

        if (!is_object($usage)) {
            return [];
        }

        return [
            'input_tokens' => $usage->input_tokens ?? null,
            'output_tokens' => $usage->output_tokens ?? null,
            'total_tokens' => $usage->total_tokens ?? null,
        ];
    }
}
