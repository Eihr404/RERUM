[CmdletBinding(DefaultParameterSetName='Ejecutar')]
param(
    [Parameter(Mandatory)] [uri] $Servidor,
    [Parameter(Mandatory)] [string] $CredencialDpapi,
    [Parameter(ParameterSetName='Ejecutar')] [switch] $SimularRetencion,
    [Parameter(Mandatory, ParameterSetName='Preparar')] [switch] $PrepararTarea,
    [Parameter(ParameterSetName='Preparar')] [TimeSpan] $HoraLocal = [TimeSpan]::FromHours(22)
)

$ErrorActionPreference = 'Stop'
if ($Servidor.Scheme -ne 'https' -or $Servidor.UserInfo -or $Servidor.AbsolutePath -ne '/' -or
    $Servidor.Query -or $Servidor.Fragment) {
    throw 'Indique la dirección HTTPS del servidor, sin credenciales, ruta ni parámetros.'
}
if ($PrepararTarea) {
    if ($HoraLocal -lt [TimeSpan]::Zero -or $HoraLocal -ge [TimeSpan]::FromDays(1)) {
        throw 'La hora debe pertenecer al día local.'
    }
    if ($CredencialDpapi.Contains('"')) { throw 'Ruta de credencial inválida.' }
    $argumentos = '-NoLogo -NoProfile -NonInteractive -File "{0}" -Servidor "{1}" -CredencialDpapi "{2}"' -f $PSCommandPath, $Servidor.AbsoluteUri, $CredencialDpapi
    $ajustes = @{ StartWhenAvailable = $true; MultipleInstances = 'IgnoreNew'; ExecutionTimeLimit = [TimeSpan]::FromMinutes(55) }
    [pscustomobject]@{
        Accion = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $argumentos
        Desencadenador = New-ScheduledTaskTrigger -Daily -At ([datetime]::Today.Add($HoraLocal))
        Ajustes = New-ScheduledTaskSettingsSet @ajustes
    }
    return
}

if (-not (Test-Path -LiteralPath $CredencialDpapi -PathType Leaf)) {
    throw 'La cuenta de la tarea necesita una credencial DPAPI provisionada por el responsable.'
}
$cuenta = Import-Clixml -LiteralPath $CredencialDpapi
if ($cuenta -isnot [pscredential]) { throw 'La credencial provisionada no es válida.' }
$base = $Servidor.GetLeftPart([UriPartial]::Authority)
$encabezado = $null
$sesion = $null
try {
    try {
        $cuerpo = @{ usuario = $cuenta.UserName; password = $cuenta.GetNetworkCredential().Password } | ConvertTo-Json -Compress
        $sesion = Invoke-RestMethod -Uri "$base/auth/login" -Method Post -Body $cuerpo -ContentType 'application/json' -TimeoutSec 20 -MaximumRedirection 0
        $cuerpo = $null
        $encabezado = @{ Authorization = "Bearer $($sesion.token)" }
        if ($SimularRetencion) {
            Invoke-RestMethod -Uri "$base/respaldos/diagnostico" -Headers $encabezado -TimeoutSec 30 -MaximumRedirection 0
        } else {
            Invoke-RestMethod -Uri "$base/respaldos/integral" -Method Post -Headers $encabezado -TimeoutSec 3000 -MaximumRedirection 0 |
                Select-Object id, nombreArchivo, fechaHora, tamanoBytes
        }
    } catch {
        throw 'La ejecución no completó el flujo HTTPS. Consulte los registros sanitizados del servidor.'
    }
} finally {
    $cuerpo = $null
    if ($encabezado) {
        try {
            Invoke-RestMethod -Uri "$base/auth/logout" -Method Post -Headers $encabezado -TimeoutSec 15 -MaximumRedirection 0 | Out-Null
        } catch {
            Write-Warning 'No se confirmó el cierre de la sesión de respaldo.'
        }
        $encabezado.Clear()
    }
    $sesion = $null
    $cuenta = $null
}
