# Finds a CANDIDATE Codex usage-exhaustion message in the stderr file of a companion review and prints the line it is on.
# The caller checks that line against the run's own error before treating the run as exhausted: the output is a candidate,
# never the verdict (docs/RULES/CROSS-REVIEW.md §7-5, DECISIONS 2026-12-07 "하네스 후속 2차 Phase 2"). tools/codex-unity.ps1
# does not call it: with `task --json` the companion writes no progress to stderr and its job log mixes runs of one thread
# and model text, so no line there can be tied to this run.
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

# Only the companion's error lines are read: "[codex] Codex error: <message>" (lib/codex.mjs:537-539, lib/tracked-jobs.mjs:
# 117-130 of the codex plugin 1.0.6). Every other line can quote text Codex ran or searched for ("Running command:",
# "Command completed:", "Searching:"), so it is never evidence.
$errorLine = '^\s*\[[^\]]*\]\s+Codex error:\s*(.*)$'
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -notmatch $errorLine) { continue }
    $message = $Matches[1]
    foreach ($pattern in $patterns) {
        if ($message -match "(?i)$pattern") {
            $line = $lines[$i].Trim()
            if ($Json) { [pscustomobject]@{ found = $true; line = $line; lineNumber = $i + 1; pattern = $pattern } | ConvertTo-Json -Compress }
            else { $line }
            exit 0
        }
    }
}
if ($Json) { [pscustomobject]@{ found = $false; line = $null; lineNumber = $null; pattern = $null } | ConvertTo-Json -Compress }
exit 1
