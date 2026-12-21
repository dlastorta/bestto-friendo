# Run in a private interactive PowerShell session. Do not use a transcript.
$ErrorActionPreference = 'Stop'
$tool = Join-Path $PSScriptRoot 'beta-welcome.mjs'
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
& $node $tool
if ($LASTEXITCODE -ne 0) { throw 'Falló la validación del lote.' }
$secret = Read-Host 'Clave de solo envio de Resend para besttofriendo.com (Enter para cancelar)' -AsSecureString
if (!$secret.Length) { return }
$oldKey = $env:RESEND_API_KEY
try {
    $env:RESEND_API_KEY = [System.Net.NetworkCredential]::new('', $secret).Password
    if (!$env:RESEND_API_KEY.StartsWith('re_')) { throw 'Formato de clave no válido.' }
    & $node $tool --send
    if ($LASTEXITCODE -ne 0) { throw 'Revisar el estado en Resend antes de continuar.' }
} finally {
    $env:RESEND_API_KEY = $oldKey
    $secret.Dispose()
}
