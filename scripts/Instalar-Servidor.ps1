[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Paquete,
    [string] $Destino = 'C:\Rerum\Servidor',
    [Parameter(Mandatory)] [string] $RaizDocumentos,
    [Parameter(Mandatory)] [string] $NombreDnsServidor,
    [ValidateRange(1024, 65535)] [int] $Puerto = 7250,
    [string] $CarpetaBinPostgres = 'C:\Program Files\PostgreSQL\17\bin',
    [string] $NombreTarea = 'RERUM API'
)

$ErrorActionPreference = 'Stop'
if (-not [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Ejecute PowerShell como administrador.'
}

$origen = [IO.Path]::GetFullPath($Paquete)
$instalacion = [IO.Path]::GetFullPath($Destino)
$ejecutable = Join-Path $instalacion 'Rerum.Server.exe'
if (-not (Test-Path -LiteralPath $origen -PathType Container) -or
    -not (Test-Path -LiteralPath (Join-Path $origen 'Rerum.Server.exe') -PathType Leaf)) {
    throw 'Paquete inválido: use la carpeta generada por scripts/Publicar-Servidor.ps1.'
}
if (Get-ScheduledTask -TaskName $NombreTarea -ErrorAction SilentlyContinue) {
    throw "Ya existe la tarea '$NombreTarea'. Use primero scripts/Desinstalar-Servidor.ps1."
}
if (-not $RaizDocumentos.StartsWith('\\', [StringComparison]::Ordinal) -or
    -not (Test-Path -LiteralPath $RaizDocumentos -PathType Container)) {
    throw 'RaizDocumentos debe ser una ruta UNC compartida existente y accesible desde el servidor.'
}
foreach ($herramienta in @('pg_dump.exe', 'pg_restore.exe')) {
    if (-not (Test-Path -LiteralPath (Join-Path $CarpetaBinPostgres $herramienta) -PathType Leaf)) {
        throw "No se encontró $herramienta en '$CarpetaBinPostgres'."
    }
}

$secretoApi = Read-Host 'Cadena de conexión Rerum (servidor PostgreSQL)' -AsSecureString
$secretoMantenimiento = Read-Host 'Cadena de mantenimiento RerumMantenimiento (vacía si se configura después)' -AsSecureString
$archivoCertificado = Read-Host 'Ruta al PFX TLS emitido para el nombre DNS del servidor'
$secretoCertificado = Read-Host 'Contraseña del PFX' -AsSecureString
if (-not (Test-Path -LiteralPath $archivoCertificado -PathType Leaf)) {
    throw 'No se encontró el certificado PFX.'
}

$certDestino = Join-Path $instalacion 'servidor.pfx'

function Convertir-Secreto([Security.SecureString] $Valor) {
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Valor)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

function Proteger-CarpetaRerum([string] $Ruta) {
    $rutas = @($Ruta) + @(Get-ChildItem -LiteralPath $Ruta -Force -Recurse -ErrorAction Stop |
        ForEach-Object { $_.FullName })
    foreach ($rutaItem in $rutas) {
        $aclItem = Get-Acl -LiteralPath $rutaItem
        $aclItem.SetAccessRuleProtection($true, $false)
        foreach ($reglaExistente in @($aclItem.Access)) {
            [void]$aclItem.RemoveAccessRuleSpecific($reglaExistente)
        }
        $esCarpeta = (Get-Item -LiteralPath $rutaItem).PSIsContainer
        $herencia = [Security.AccessControl.InheritanceFlags]::None
        if ($esCarpeta) {
            $herencia = [Security.AccessControl.InheritanceFlags]::ContainerInherit -bor
                [Security.AccessControl.InheritanceFlags]::ObjectInherit
        }
        foreach ($identidad in @('S-1-5-18', 'S-1-5-32-544')) {
            $reglaNueva = [Security.AccessControl.FileSystemAccessRule]::new(
                $identidad, 'FullControl', $herencia, 'None', 'Allow')
            $aclItem.AddAccessRule($reglaNueva)
        }
        Set-Acl -LiteralPath $rutaItem -AclObject $aclItem
    }
}

try {
    $clavePfx = Convertir-Secreto $secretoCertificado
    $certificado = [Security.Cryptography.X509Certificates.X509Certificate2]::new(
        $archivoCertificado, $clavePfx, [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
    try {
        if (-not $certificado.HasPrivateKey -or $certificado.NotBefore -gt [DateTime]::UtcNow
            -or $certificado.NotAfter -le [DateTime]::UtcNow) {
            throw 'El PFX no contiene una clave privada válida o el certificado está vencido.'
        }
        $nombresCertificado = @($certificado.DnsNameList | ForEach-Object { $_.Unicode })
        if ($NombreDnsServidor -notin $nombresCertificado) {
            throw 'El certificado TLS no incluye el nombre DNS indicado en sus nombres alternativos (SAN).'
        }
        $cadenaCertificado = [Security.Cryptography.X509Certificates.X509Chain]::new()
        try {
            if (-not $cadenaCertificado.Build($certificado)) {
                throw 'La cadena TLS no es confiable en el servidor. Instale previamente la CA aprobada.'
            }
        }
        finally { $cadenaCertificado.Dispose() }
    }
    finally { $certificado.Dispose() }

    New-Item -ItemType Directory -Force -Path $instalacion, 'C:\Rerum\imagenes', 'C:\Rerum\respaldos' | Out-Null
    Proteger-CarpetaRerum $instalacion
    Proteger-CarpetaRerum 'C:\Rerum\imagenes'
    Proteger-CarpetaRerum 'C:\Rerum\respaldos'
    Copy-Item -Path (Join-Path $origen '*') -Destination $instalacion -Recurse -Force
    Copy-Item -LiteralPath $archivoCertificado -Destination $certDestino -Force

    $configuracion = [ordered]@{
        ConnectionStrings = [ordered]@{
            Rerum = Convertir-Secreto $secretoApi
            RerumMantenimiento = Convertir-Secreto $secretoMantenimiento
        }
        Kestrel = [ordered]@{
            Endpoints = [ordered]@{
                Https = [ordered]@{
                    Url = "https://0.0.0.0:$Puerto"
                    Certificate = [ordered]@{
                        Path = $certDestino
                        Password = $clavePfx
                    }
                }
            }
        }
        Archivos = [ordered]@{ Imagenes = 'C:\Rerum\imagenes'; Documentos = $RaizDocumentos }
        Respaldos = [ordered]@{
            Carpeta = 'C:\Rerum\respaldos'
            RutaPgDump = Join-Path $CarpetaBinPostgres 'pg_dump.exe'
            RutaPgRestore = Join-Path $CarpetaBinPostgres 'pg_restore.exe'
        }
    }
    $configPath = Join-Path $instalacion 'appsettings.Production.json'
    $json = $configuracion | ConvertTo-Json -Depth 8
    [IO.File]::WriteAllText($configPath, $json, [Text.UTF8Encoding]::new($false))
    $launcherPath = Join-Path $instalacion 'Iniciar-Rerum.ps1'
    $instalacionScript = $instalacion.Replace("'", "''")
    $ejecutableScript = $ejecutable.Replace("'", "''")
    $launcher = @"
`$ErrorActionPreference = 'Stop'
`$env:ASPNETCORE_ENVIRONMENT = 'Production'
Set-Location -LiteralPath '$instalacionScript'
& '$ejecutableScript'
exit `$LASTEXITCODE
"@
    [IO.File]::WriteAllText($launcherPath, $launcher, [Text.UTF8Encoding]::new($false))
    Proteger-CarpetaRerum $instalacion
    Proteger-CarpetaRerum 'C:\Rerum\imagenes'
    Proteger-CarpetaRerum 'C:\Rerum\respaldos'
    $powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $accion = New-ScheduledTaskAction -Execute $powershell `
        -Argument "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$launcherPath`"" `
        -WorkingDirectory $instalacion
    $disparador = New-ScheduledTaskTrigger -AtStartup
    $principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
    $configTarea = New-ScheduledTaskSettingsSet -RestartCount 5 -RestartInterval (New-TimeSpan -Minutes 1) `
        -ExecutionTimeLimit ([TimeSpan]::Zero) -StartWhenAvailable
    Register-ScheduledTask -TaskName $NombreTarea -Action $accion -Trigger $disparador -Principal $principal `
        -Settings $configTarea -Description 'API local de RERUM; configuración protegida por ACL.' | Out-Null
    New-NetFirewallRule -DisplayName 'RERUM API HTTPS' -Direction Inbound -Action Allow -Protocol TCP `
        -LocalPort $Puerto -Profile Domain,Private | Out-Null
    Start-ScheduledTask -TaskName $NombreTarea
    Start-Sleep -Seconds 3
    $estado = Get-ScheduledTask -TaskName $NombreTarea
    if ($estado.State -ne 'Running') {
        throw "La tarea no quedó activa (estado: $($estado.State)). Revise el registro de tareas y Event Viewer."
    }
    Write-Host "API iniciada con TLS en puerto $Puerto. La tarea programada usa LocalSystem."
    Write-Host 'Pruebe /health y /health/ready desde el servidor y luego desde un cliente autorizado.'
}
catch {
    Unregister-ScheduledTask -TaskName $NombreTarea -Confirm:$false -ErrorAction SilentlyContinue
    Remove-NetFirewallRule -DisplayName 'RERUM API HTTPS' -ErrorAction SilentlyContinue
    throw
}
finally {
    $secretoApi.Dispose()
    $secretoMantenimiento.Dispose()
    $secretoCertificado.Dispose()
}
