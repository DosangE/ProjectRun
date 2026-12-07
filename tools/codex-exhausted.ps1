# Finds a Codex usage-exhaustion message in a Codex output file (the stderr log of tools/codex-unity.ps1, or the stderr file
# of a companion review) and prints the line it is on, so the "Codex 리뷰 못 함: <소진 원문>" quote and the fallback review in
# docs/RULES/CROSS-REVIEW.md §7-5 rest on the error text itself (DECISIONS 2026-12-06 "Codex 사용량 소진 때 대체 검토").
#
# The patterns are the one list of what counts as exhaustion. They come from the strings in codex.exe of codex-cli 0.174.0
# (docs/PROPOSAL_HARNESS_FOLLOWUP_2.md 4-1); a real exhaustion has not been seen yet. Left out on purpose, because they
# pass with time or are settings problems: rate limits / HTTP 429, server overloaded, context window, session budget and
# API-key / project / organization spend limits.
#
#   0 found     the first matching line is printed (with -Json: {found, line, lineNumber, pattern})
#   1 not found
#   2 the file is missing or cannot be read (the reason goes to stderr)
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/codex-exhausted.ps1 -Log <file> [-Json]
param(
    [Parameter(Mandatory = $true)][string]$Log,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'
$patterns = @(
    "hit your usage limit",
    "reached your usage limit",
    "usage limit reached",
    "workspace is out of credits",
    "Quota exceeded\. Check your plan",
    "\busage_limit_exceeded\b",
    "\busageLimitExceeded\b",
    "\bquota_exceeded\b",
    "\bQuotaExceeded\b"
)

if (-not (Test-Path -LiteralPath $Log -PathType Leaf)) {
    [Console]::Error.WriteLine("codex-exhausted: no file at $Log")
    exit 2
}
try { $lines = [System.IO.File]::ReadAllLines((Resolve-Path -LiteralPath $Log).ProviderPath, [System.Text.Encoding]::UTF8) }
catch {
    [Console]::Error.WriteLine("codex-exhausted: cannot read ${Log}: $($_.Exception.Message)")
    exit 2
}

# Lines where the companion echoes what Codex runs ("[codex] Running command: ...", lib/codex.mjs of the codex plugin)
# can quote any text, so they are not read: a command that merely mentions "quota_exceeded" is not an exhaustion.
$echo = '^\s*\[codex\]\s+Running (command|tool):'
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match $echo) { continue }
    foreach ($pattern in $patterns) {
        if ($lines[$i] -match "(?i)$pattern") {
            $line = $lines[$i].Trim()
            if ($Json) { [pscustomobject]@{ found = $true; line = $line; lineNumber = $i + 1; pattern = $pattern } | ConvertTo-Json -Compress }
            else { $line }
            exit 0
        }
    }
}
if ($Json) { [pscustomobject]@{ found = $false; line = $null; lineNumber = $null; pattern = $null } | ConvertTo-Json -Compress }
exit 1
