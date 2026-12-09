param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('GenerateTemplateCatalog', 'CheckTemplateCatalog', 'VerifyWorkspace', 'VerifyWorkspaceFull')]
    [string]$Task
)

$ErrorActionPreference = 'Stop'
$bash = Get-Command bash -CommandType Application -ErrorAction SilentlyContinue
if (-not $bash) {
    throw 'Bash is required. On Windows, put Git for Windows Bash on PATH.'
}
$root = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $root
try {
    & $bash.Source './scripts/quality/pipeline-task.sh' $Task
    $result = $LASTEXITCODE
}
finally {
    Pop-Location
}
exit $result
