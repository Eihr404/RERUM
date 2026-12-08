[CmdletBinding()]
param([string] $NombreTarea = 'RERUM API')

$ErrorActionPreference = 'Stop'
if (-not [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Ejecute PowerShell como administrador.'
}

Stop-ScheduledTask -TaskName $NombreTarea -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName $NombreTarea -Confirm:$false -ErrorAction SilentlyContinue
Remove-NetFirewallRule -DisplayName 'RERUM API HTTPS' -ErrorAction SilentlyContinue
Write-Host 'Se quitó la tarea y la regla de firewall. Se conservaron binarios, configuración, certificado y datos.'
