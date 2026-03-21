<?php

declare(strict_types=1);

namespace Plexorin\AI;

use Plexorin\Models\AIMessageModel;
use Plexorin\Models\ErrorModel;
use Plexorin\Shared\API;
use Plexorin\Shared\Logger;
use Plexorin\Shared\Util;

final class History
{
    private const int DEFAULT_HISTORY_LIMIT = 30;

    // Model history includes function_call + function_call_output pairs.
    private const array MODEL_HISTORY_ROLES = ['user', 'assistant', 'function_call', 'function_call_output'];
    private const array ALLOWED_DB_ROLES = ['user', 'assistant', 'system', 'function_call', 'function_call_output'];

    private const array PRICING_PER_1M = [
        'gpt-4.1' => ['input' => 2.00, 'output' => 8.00],
        'gpt-4.1-mini' => ['input' => 0.40, 'output' => 1.60],
        'gpt-4.1-mini-2025-04-14' => ['input' => 0.40, 'output' => 1.60],
        'gpt-4.1-nano' => ['input' => 0.10, 'output' => 0.40],
    ];

    private static array $historyCache = [];

    public function buildHistoryMessages(
        int $userID,
        int $conversationID,
        ?int $assistantID = null,
        int $limit = self::DEFAULT_HISTORY_LIMIT,
        bool $forceRefresh = false
    ): array|ErrorModel {
        if ($userID <= 0 || $conversationID <= 0) {
            return new ErrorModel([
                'code' => 400,
                'message' => 'Valid userID and conversationID are required.',
            ]);
        }

        if ($assistantID !== null && $assistantID <= 0) {
            $assistantID = null;
        }

        if ($limit < 1) {
            $limit = self::DEFAULT_HISTORY_LIMIT;
        }

        $cacheKey = $this->buildCacheKey($userID, $conversationID, $assistantID, $limit);

        if (!$forceRefresh && isset(self::$historyCache[$cacheKey])) {
            return self::$historyCache[$cacheKey]['items'];
        }

        try {
            $model = new AIMessageModel([
                'user_id' => $userID,
                'conversation_id' => $conversationID,
            ]);

            if ($assistantID !== null) {
                $model->assistant_id = $assistantID;
            }

            $model->orderBy(['id' => 'DESC']);
            $model->limit(0, $limit);

            $rows = API::sdk()->select($model);
            if (API::sdk()->isError($rows)) {
                return $rows;
            }

            if (empty($rows)) {
                self::$historyCache[$cacheKey] = [
                    'user_id' => $userID,
                    'conversation_id' => $conversationID,
                    'assistant_id' => $assistantID,
                    'limit' => $limit,
                    'items' => [],
                ];

                return [];
            }

            $rows = array_reverse($rows);
            $history = [];

            foreach ($rows as $row) {
                $data = $row->toArray();

                $item = $this->mapRowToHistoryItem($data);
                if ($item !== null) {
                    $history[] = $item;
                }
            }

            $history = $this->filterValidToolHistory($history);

            self::$historyCache[$cacheKey] = [
                'user_id' => $userID,
                'conversation_id' => $conversationID,
                'assistant_id' => $assistantID,
                'limit' => $limit,
                'items' => $history,
            ];

            return $history;
        } catch (\Throwable $e) {
            Logger::error([
                'message' => $e->getMessage(),
                'context' => [
                    'user_id' => $userID,
                    'conversation_id' => $conversationID,
                    'assistant_id' => $assistantID,
                    'limit' => $limit,
                ],
            ], 'AI_HISTORY_BUILD_ERROR');

            return new ErrorModel([
                'code' => 500,
                'message' => 'Failed to build history messages.',
            ]);
        }
    }

    public function saveMessage(
        int $userID,
        int $conversationID,
        string $role,
        string $message,
        ?string $model = null,
        ?string $source = null,
        ?int $assistantID = null,
        ?string $responseID = null,
        ?string $toolCallID = null,
        ?string $toolName = null,
        array|string|null $toolArgs = null,
        ?int $inputTokens = null,
        ?int $outputTokens = null,
        ?int $totalTokens = null,
        ?float $costUsd = null
    ): bool|ErrorModel {
        $role = trim($role);
        $message = trim($message);
        $model = trim((string) $model);
        $source = trim((string) $source);
        $responseID = trim((string) $responseID);
        $toolCallID = trim((string) $toolCallID);
        $toolName = trim((string) $toolName);

        if ($userID <= 0 || $conversationID <= 0) {
            return new ErrorModel([
                'code' => 400,
                'message' => 'Valid userID and conversationID are required.',
            ]);
        }

        if ($assistantID !== null && $assistantID <= 0) {
            $assistantID = null;
        }

        if ($role === '' || $message === '') {
            return new ErrorModel([
                'code' => 422,
                'message' => 'Role and message are required.',
            ]);
        }

        if (!in_array($role, self::ALLOWED_DB_ROLES, true)) {
            return new ErrorModel([
                'code' => 422,
                'message' => 'Invalid role.',
            ]);
        }

        if (($inputTokens !== null && $inputTokens < 0)
            || ($outputTokens !== null && $outputTokens < 0)
            || ($totalTokens !== null && $totalTokens < 0)
        ) {
            return new ErrorModel([
                'code' => 422,
                'message' => 'Token values must be non-negative.',
            ]);
        }

        if ($costUsd !== null && ($costUsd < 0 || is_nan($costUsd) || is_infinite($costUsd))) {
            return new ErrorModel([
                'code' => 422,
                'message' => 'Invalid costUsd.',
            ]);
        }

        if ($totalTokens === null && $inputTokens !== null && $outputTokens !== null) {
            $totalTokens = $inputTokens + $outputTokens;
        }

        if ($costUsd === null && $model !== '' && $inputTokens !== null && $outputTokens !== null) {
            $costUsd = $this->calculateCostUsd($model, $inputTokens, $outputTokens);
        }

        $toolArgsEncoded = $this->encodeToolArgs($toolArgs);
        if ($toolArgs !== null && $toolArgsEncoded === null) {
            return new ErrorModel([
                'code' => 422,
                'message' => 'Invalid toolArgs.',
            ]);
        }

        try {
            $insertModel = new AIMessageModel([
                'user_id' => $userID,
                'conversation_id' => $conversationID,
                'role' => $role,
                'message' => str_replace(Runner::META_PRETEXT, '', $message),
                'model' => $model,
                'created_at' => Util::getUtcNow(),
            ]);

            if ($assistantID !== null) {
                $insertModel->assistant_id = $assistantID;
            }

            if ($source !== '') {
                $insertModel->source = $source;
            }

            if ($responseID !== '') {
                $insertModel->response_id = $responseID;
            }

            if ($toolCallID !== '') {
                $insertModel->tool_call_id = $toolCallID;
            }

            if ($toolName !== '') {
                $insertModel->tool_name = $toolName;
            }

            if ($toolArgsEncoded !== null && $toolArgsEncoded !== '') {
                $insertModel->tool_args = $toolArgsEncoded;
            }

            if ($inputTokens !== null) {
                $insertModel->input_tokens = $inputTokens;
            }

            if ($outputTokens !== null) {
                $insertModel->output_tokens = $outputTokens;
            }

            if ($totalTokens !== null) {
                $insertModel->total_tokens = $totalTokens;
            }

            if ($costUsd !== null) {
                $insertModel->cost_usd = $costUsd;
            }

            $insertResult = API::sdk()->insert($insertModel);

            if (API::sdk()->isError($insertResult)) {
                return $insertResult;
            }

            $this->appendToLoadedCaches(
                userID: $userID,
                conversationID: $conversationID,
                assistantID: $assistantID,
                role: $role,
                message: $message,
                toolCallID: $toolCallID !== '' ? $toolCallID : null,
                toolName: $toolName !== '' ? $toolName : null
            );

            return true;
        } catch (\Throwable $e) {
            Logger::error([
                'message' => $e->getMessage(),
                'context' => [
                    'user_id' => $userID,
                    'conversation_id' => $conversationID,
                    'assistant_id' => $assistantID,
                    'role' => $role,
                    'tool_call_id' => $toolCallID,
                    'tool_name' => $toolName,
                ],
            ], 'AI_HISTORY_SAVE_MESSAGE_ERROR');

            return new ErrorModel([
                'code' => 500,
                'message' => 'Failed to save message.',
            ]);
        }
    }

    public function calculateCostUsd(string $model, int $inputTokens, int $outputTokens): float
    {
        if (!isset(self::PRICING_PER_1M[$model])) {
            return 0.0;
        }

        $p = self::PRICING_PER_1M[$model];

        $inputCost = ($inputTokens / 1_000_000) * $p['input'];
        $outputCost = ($outputTokens / 1_000_000) * $p['output'];

        return $inputCost + $outputCost;
    }

    private function buildCacheKey(int $userID, int $conversationID, ?int $assistantID, int $limit): string
    {
        return 'u:' . $userID . '|c:' . $conversationID . '|a:' . (int) ($assistantID ?? 0) . '|l:' . $limit;
    }

    private function mapRowToHistoryItem(array $row): ?array
    {
        $role = trim((string) ($row['role'] ?? ''));
        $content = trim((string) ($row['message'] ?? ''));

        if (!in_array($role, self::MODEL_HISTORY_ROLES, true)) {
            return null;
        }

        if ($role === 'user' || $role === 'assistant') {
            if ($content === '') {
                return null;
            }

            return [
                'role' => $role,
                'content' => $content,
            ];
        }

        $toolCallID = trim((string) ($row['tool_call_id'] ?? ''));

        if ($role === 'function_call') {
            $toolName = trim((string) ($row['tool_name'] ?? ''));
            if ($toolCallID === '' || $toolName === '') {
                return null;
            }

            $arguments = $this->normalizeJsonString($content);
            if ($arguments === null) {
                $arguments = $this->normalizeJsonString((string) ($row['tool_args'] ?? ''));
            }

            return [
                'type' => 'function_call',
                'call_id' => $toolCallID,
                'name' => $toolName,
                'arguments' => $arguments ?? '{}',
            ];
        }

        if ($content === '' || $toolCallID === '') {
            return null;
        }

        return [
            'type' => 'function_call_output',
            'call_id' => $toolCallID,
            'output' => $content,
        ];
    }

    private function encodeToolArgs(array|string|null $toolArgs): ?string
    {
        if ($toolArgs === null) {
            return null;
        }

        if (is_string($toolArgs)) {
            $toolArgs = trim($toolArgs);
            return $toolArgs === '' ? null : $toolArgs;
        }

        try {
            return json_encode($toolArgs, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR);
        } catch (\Throwable) {
            return null;
        }
    }

    private function appendToLoadedCaches(
        int $userID,
        int $conversationID,
        ?int $assistantID,
        string $role,
        string $message,
        ?string $toolCallID = null,
        ?string $toolName = null
    ): void {
        if (!in_array($role, self::MODEL_HISTORY_ROLES, true)) {
            return;
        }

        $targetAssistantId = (int) ($assistantID ?? 0);

        foreach (self::$historyCache as $key => $entry) {
            $entryUserId = (int) ($entry['user_id'] ?? -1);
            $entryConversationId = (int) ($entry['conversation_id'] ?? -1);
            $entryAssistantId = (int) ($entry['assistant_id'] ?? 0);
            $entryLimit = (int) ($entry['limit'] ?? self::DEFAULT_HISTORY_LIMIT);

            if (
                $entryUserId !== $userID
                || $entryConversationId !== $conversationID
                || $entryAssistantId !== $targetAssistantId
            ) {
                continue;
            }

            if ($role === 'function_call') {
                if (empty($toolCallID) || empty($toolName)) {
                    continue;
                }

                $item = [
                    'type' => 'function_call',
                    'call_id' => $toolCallID,
                    'name' => $toolName,
                    'arguments' => $this->normalizeJsonString($message) ?? '{}',
                ];
            } elseif ($role === 'function_call_output') {
                if (empty($toolCallID)) {
                    continue;
                }

                $item = [
                    'type' => 'function_call_output',
                    'call_id' => $toolCallID,
                    'output' => $message,
                ];
            } else {
                $item = [
                    'role' => $role,
                    'content' => $message,
                ];
            }

            self::$historyCache[$key]['items'][] = $item;

            self::$historyCache[$key]['items'] = $this->filterValidToolHistory(self::$historyCache[$key]['items']);

            if (count(self::$historyCache[$key]['items']) > $entryLimit) {
                self::$historyCache[$key]['items'] = array_slice(
                    self::$historyCache[$key]['items'],
                    -1 * $entryLimit
                );
            }
        }
    }

    /**
     * Prevent orphan tool outputs from being sent to the model.
     *
     * @param array<int, array<string, mixed>> $history
     * @return array<int, array<string, mixed>>
     */
    private function filterValidToolHistory(array $history): array
    {
        $filtered = [];
        $seenFunctionCalls = [];

        foreach ($history as $item) {
            $type = trim((string) ($item['type'] ?? ''));

            if ($type === 'function_call') {
                $callID = trim((string) ($item['call_id'] ?? ''));
                if ($callID === '') {
                    continue;
                }

                $seenFunctionCalls[$callID] = true;
                $filtered[] = $item;
                continue;
            }

            if ($type === 'function_call_output') {
                $callID = trim((string) ($item['call_id'] ?? ''));
                if ($callID === '' || !isset($seenFunctionCalls[$callID])) {
                    continue;
                }

                $filtered[] = $item;
                continue;
            }

            $filtered[] = $item;
        }

        return $filtered;
    }

    private function normalizeJsonString(string $value): ?string
    {
        $value = trim($value);
        if ($value === '') {
            return null;
        }

        $decoded = json_decode($value, true);
        if (json_last_error() !== JSON_ERROR_NONE) {
            return null;
        }

        try {
            return json_encode($decoded, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR);
        } catch (\Throwable) {
            return null;
        }
    }
}
