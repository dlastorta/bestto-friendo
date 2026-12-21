param([switch]$Dialog)
# Run in a private interactive PowerShell session. Do not use a transcript.
$ErrorActionPreference = 'Stop'
$tool = Join-Path $PSScriptRoot 'beta-welcome.mjs'
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
& $node $tool
if ($LASTEXITCODE -ne 0) { throw 'Falló la validación del lote.' }
$oldKey = $env:RESEND_API_KEY
try {
    do {
        if ($Dialog) {
            Add-Type -AssemblyName System.Windows.Forms
            $form = [System.Windows.Forms.Form]::new()
            try {
                $form.Text = 'Bestto Friendo | Invitaciones desde noreply@besttofriendo.com'
                $form.StartPosition = 'CenterScreen'
                $form.ClientSize = [System.Drawing.Size]::new(560,145)
                $label = [System.Windows.Forms.Label]::new()
                $label.SetBounds(16,16,528,25)
                $label.Text = 'Pegá la clave de envío de Resend (re_...) para el lote validado.'
                $inputBox = [System.Windows.Forms.TextBox]::new()
                $inputBox.SetBounds(16,46,528,30)
                $inputBox.UseSystemPasswordChar = $true
                $submit = [System.Windows.Forms.Button]::new()
                $submit.SetBounds(295,90,248,36)
                $submit.Text = 'Enviar invitaciones pendientes'
                $submit.DialogResult = 'OK'
                $form.Controls.AddRange(@($label, $inputBox, $submit))
                $form.AcceptButton = $submit
                Write-Host 'Esperando confirmación en el formulario privado.'
                if ($form.ShowDialog() -ne 'OK') { Write-Host 'Cancelado'; return }
                $env:RESEND_API_KEY = $inputBox.Text.Trim()
            } finally { $form.Dispose() }
        } else {
            $secret = Read-Host 'Clave de solo envio de Resend para besttofriendo.com (Enter para cancelar)' -AsSecureString
            if (!$secret.Length) { $secret.Dispose(); return }
            $env:RESEND_API_KEY = [System.Net.NetworkCredential]::new('', $secret).Password.Trim()
            $secret.Dispose()
        }
        $valid = $env:RESEND_API_KEY -cmatch '^re_[a-zA-Z0-9_-]+$'
        if (!$valid) { Write-Warning 'Formato no reconocido. Pegá solamente la clave completa de Resend.' }
    } until ($valid)
    & $node $tool --send
    if ($LASTEXITCODE -ne 0) { throw 'Revisar el estado en Resend antes de continuar.' }
} finally {
    $env:RESEND_API_KEY = $oldKey
}
