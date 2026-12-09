[CmdletBinding()]
param(
    [ValidateSet('Completa','F2Focalizado','F3Focalizado','F4Focalizado','Usuarios','Inventario','Compras','Movimientos','Prestamos','Bajas','Importacion','WPF')]
    [string]$Modo = 'Completa',
    [switch]$SinPostgreSQL,
    [switch]$EnsayoRestauracionAutorizado,
    [switch]$ZipIntegral,
    [string]$IdentidadControlF4
)

$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$raizResultados = Join-Path $env:TEMP 'rerum-validacion-resultados'
$idEjecucion = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$artefactos = Join-Path (Join-Path $env:TEMP 'rerum-validacion-artifacts') $idEjecucion
$resultados = Join-Path $raizResultados $idEjecucion
New-Item -ItemType Directory -Force -Path $artefactos,$resultados | Out-Null
$resumenSuites = [System.Collections.Generic.List[object]]::new()
$fallosEjecucion = [System.Collections.Generic.List[string]]::new()

function Invoke-Dotnet([string[]]$Argumentos) {
    & dotnet @Argumentos
    if ($LASTEXITCODE -ne 0) { throw "Falló dotnet $($Argumentos -join ' '). Código $LASTEXITCODE." }
}

function New-ConnectionString([pscredential]$Cuenta) {
    $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
    $builder['Host'] = '127.0.0.1'
    $builder['Port'] = 5433
    $builder['Database'] = 'rerum_test_control'
    $builder['Username'] = $Cuenta.UserName
    $builder['Password'] = $Cuenta.GetNetworkCredential().Password
    return $builder.ConnectionString
}

function Get-ResumenTrx([string]$Ruta) {
    [xml]$documento = Get-Content -Raw -LiteralPath $Ruta
    $nodos = $documento.SelectNodes("//*[local-name()='UnitTestResult']")
    return [pscustomobject]@{
        Correctas = @($nodos | Where-Object outcome -eq 'Passed').Count
        Fallidas = @($nodos | Where-Object outcome -eq 'Failed').Count
        Omitidas = @($nodos | Where-Object outcome -in @('NotExecuted','Skipped')).Count
    }
}

function Synchronize-TestSqlFiles([string]$DirectorioSalida) {
    $fuentes = @(
        @{ Origen = 'database/01_schema.sql'; Destino = '01_schema.sql' },
        @{ Origen = 'database/privilegios_auditoria.sql'; Destino = 'privilegios_auditoria.sql' }
    )
    foreach ($archivo in Get-ChildItem -LiteralPath 'scripts/pruebas-postgresql' -Filter '*.sql' -File) {
        $fuentes += @{ Origen = $archivo.FullName; Destino = $archivo.Name }
    }
    $evidencia = foreach ($fuente in $fuentes) {
        $origen = if ([IO.Path]::IsPathRooted($fuente.Origen)) { $fuente.Origen } else { Join-Path $raiz $fuente.Origen }
        $destino = Join-Path $DirectorioSalida $fuente.Destino
        if (-not (Test-Path -LiteralPath $origen)) { throw "No existe el SQL fuente esperado: $origen" }
        Copy-Item -LiteralPath $origen -Destination $destino -Force
        $hashOrigen = (Get-FileHash -LiteralPath $origen -Algorithm SHA256).Hash
        $hashDestino = (Get-FileHash -LiteralPath $destino -Algorithm SHA256).Hash
        if ($hashOrigen -ne $hashDestino) { throw "El SQL de salida difiere de su fuente: $($fuente.Destino)" }
        "$($fuente.Destino) SHA256 $hashDestino"
    }
    $evidencia | Set-Content -LiteralPath (Join-Path $resultados 'SqlCopiados.sha256.txt') -Encoding utf8
}

$envs = @('RERUM_TEST_CONNECTION','RERUM_TEST_OPERATIVA','RERUM_TEST_AUTORIZAR_TEMPORALES',
    'RERUM_TEST_AUTORIZAR_RESTAURACION','RERUM_TEST_IDENTIDAD_CONTROL','RERUM_INVENTARIO_XLSX')
$previos = @{}
foreach ($nombre in $envs) { $previos[$nombre] = [Environment]::GetEnvironmentVariable($nombre,'Process') }
$fallo = $false
try {
    Set-Location $raiz
    if (-not (Test-Path 'Rerum.sln')) { throw 'Ejecute el validador desde una copia completa de RERUM.' }

    if ($ZipIntegral -and -not $EnsayoRestauracionAutorizado) {
        throw 'El ensayo ZIP requiere autorización de restauración aislada.'
    }

    if ($EnsayoRestauracionAutorizado -and ($Modo -ne 'F4Focalizado' -or $SinPostgreSQL -or
        [string]::IsNullOrWhiteSpace($IdentidadControlF4))) {
        throw 'El ensayo exige F4Focalizado, la identidad de control previamente autorizada y PostgreSQL aislado.'
    }
    $requierePostgres = -not $SinPostgreSQL -and $Modo -ne 'WPF' -and ($Modo -ne 'F4Focalizado' -or $EnsayoRestauracionAutorizado)
    if ($Modo -eq 'F4Focalizado' -and -not $EnsayoRestauracionAutorizado) {
        foreach ($nombre in $envs) { Remove-Item "Env:$nombre" -ErrorAction SilentlyContinue }
    }
    if ($requierePostgres) {
        $verificadorPuerto = [System.Net.Sockets.TcpClient]::new()
        try {
            $conexionLocal = $verificadorPuerto.ConnectAsync('127.0.0.1',5433)
            if (-not $conexionLocal.Wait([TimeSpan]::FromSeconds(2)) -or -not $verificadorPuerto.Connected) {
                throw 'No se detectó un servidor local escuchando en el puerto 5433.'
            }
        } finally {
            $verificadorPuerto.Dispose()
        }
        $mantenedor = Get-Credential -Message 'Credencial del rol rerum_test_mantenedor en la instancia aislada :5433'
        $operador = Get-Credential -Message 'Credencial del rol rerum_test_operador en la instancia aislada :5433'
        if ($mantenedor.UserName -ne 'rerum_test_mantenedor' -or $operador.UserName -ne 'rerum_test_operador') {
            throw 'Los nombres de usuario no coinciden con los roles autorizados de pruebas.'
        }
        $env:RERUM_TEST_CONNECTION = New-ConnectionString $mantenedor
        $env:RERUM_TEST_OPERATIVA = New-ConnectionString $operador
        $env:RERUM_TEST_AUTORIZAR_TEMPORALES = 'SI'
        Remove-Item Env:RERUM_TEST_AUTORIZAR_RESTAURACION,Env:RERUM_INVENTARIO_XLSX -ErrorAction SilentlyContinue
        if ($EnsayoRestauracionAutorizado) {
            $env:RERUM_TEST_IDENTIDAD_CONTROL = $IdentidadControlF4
            $env:RERUM_TEST_AUTORIZAR_RESTAURACION = 'SI'
        }
        $mantenedor = $null; $operador = $null
    }

    foreach ($fase in @(
        @{ Nombre = 'restore'; Argumentos = @('restore','Rerum.sln','--artifacts-path',$artefactos) },
        @{ Nombre = 'build'; Argumentos = @('build','Rerum.sln','--no-restore','--artifacts-path',$artefactos,'--verbosity','minimal') },
        @{ Nombre = 'format'; Argumentos = @('format','Rerum.sln','--verify-no-changes','--no-restore') }
    )) {
        try {
            Invoke-Dotnet $fase.Argumentos
            $resumenSuites.Add([pscustomobject]@{ Suite = $fase.Nombre; Correctas = 1; Fallidas = 0; Omitidas = 0; Resultado = 'Correcta' })
        } catch {
            $fallosEjecucion.Add($fase.Nombre)
            $resumenSuites.Add([pscustomobject]@{ Suite = $fase.Nombre; Correctas = 0; Fallidas = 1; Omitidas = 0; Resultado = $_.Exception.Message })
            Write-Warning $_
        }
    }

    $proyectos = switch ($Modo) {
        'WPF' { @('tests/Rerum.Desktop.Tests/Rerum.Desktop.Tests.csproj') }
        'F3Focalizado' { @('tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj') }
        'F2Focalizado' { @('tests/Rerum.UnitTests/Rerum.UnitTests.csproj','tests/Rerum.Desktop.Tests/Rerum.Desktop.Tests.csproj','tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj') }
        default { @('tests/Rerum.UnitTests/Rerum.UnitTests.csproj','tests/Rerum.Desktop.Tests/Rerum.Desktop.Tests.csproj','tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj') }
    }
    $filtro = switch ($Modo) {
        'F2Focalizado' { $null }
        'F3Focalizado' { 'FullyQualifiedName=Rerum.IntegrationTests.IndicadoresTests.ResumenCuentaOperacionesPorPeriodoYEstado|FullyQualifiedName~Rerum.IntegrationTests.HealthCheckApiTests' }
        'Usuarios' { 'FullyQualifiedName~Usuarios|FullyQualifiedName~AutenticacionFlujoApi' }
        'Inventario' { 'FullyQualifiedName~Movimientos|FullyQualifiedName~Productos|FullyQualifiedName~Compras|FullyQualifiedName~Bajas|FullyQualifiedName~Aprobaciones' }
        'Compras' { 'FullyQualifiedName~Compras|FullyQualifiedName~Adquisiciones|FullyQualifiedName~Aprobaciones' }
        'Movimientos' { 'FullyQualifiedName~Movimientos|FullyQualifiedName~Aprobaciones' }
        'Prestamos' { 'FullyQualifiedName~Prestamos|FullyQualifiedName~AprobacionPrestamos|FullyQualifiedName~Aprobaciones' }
        'Bajas' { 'FullyQualifiedName~Bajas|FullyQualifiedName~Aprobaciones' }
        'Importacion' { 'FullyQualifiedName~Importacion|FullyQualifiedName~BajasImportacion' }
        default { $null }
    }

    if ($fallosEjecucion.Count -eq 0) {
        if ($Modo -ne 'WPF') {
            $salidaIntegracion = Join-Path $artefactos 'bin/Rerum.IntegrationTests/debug'
            Synchronize-TestSqlFiles $salidaIntegracion
        }
        if ($EnsayoRestauracionAutorizado) {
            $proyectos = @('tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj')
        }
        foreach ($proyecto in $proyectos) {
            $nombre = [IO.Path]::GetFileNameWithoutExtension($proyecto)
            $filtroProyecto = $filtro
            if ($Modo -eq 'F2Focalizado') {
                $filtroProyecto = switch ($nombre) {
                    'Rerum.UnitTests' { 'FullyQualifiedName~UsuariosAdministracionServiceTests' }
                    'Rerum.Desktop.Tests' { 'FullyQualifiedName~PresentacionAuditoriaTests|FullyQualifiedName~ModulosOperativosF2Tests' }
                    'Rerum.IntegrationTests' { 'FullyQualifiedName~UsuariosPostgresTests|FullyQualifiedName~AutenticacionFlujoApiTests|FullyQualifiedName~HealthCheckApiTests' }
                }
            }
            if ($Modo -eq 'F4Focalizado') {
                $filtroProyecto = switch ($nombre) {
                    'Rerum.UnitTests' { 'FullyQualifiedName~RespaldosServiceTests|FullyQualifiedName~RespaldosPresentacionTests' }
                    'Rerum.Desktop.Tests' { 'FullyQualifiedName~UnaEtiquetaExistenteAdoptaElTemaSinRecrearse' }
                    'Rerum.IntegrationTests' {
                        if ($ZipIntegral) { 'FullyQualifiedName=Rerum.IntegrationTests.RespaldoZipHttpsTests.CapturaVerificaYRestauraUnZipPorHttps' }
                        elseif ($EnsayoRestauracionAutorizado) { 'FullyQualifiedName~RespaldosPostgresTests' }
                        else { 'FullyQualifiedName~CapturaF4Tests|FullyQualifiedName~PaqueteRespaldoTests|FullyQualifiedName~HerramientasRespaldoPostgresTests|FullyQualifiedName~RestauracionDeRespaldoPorApi|FullyQualifiedName~RestauracionSobreLaBaseVigente|FullyQualifiedName~RespaldosSinToken' }
                    }
                }
            }
            $trx = Join-Path $resultados "$nombre-$Modo.trx"
            $argumentos = @('test',$proyecto,'--no-build','--no-restore','--artifacts-path',$artefactos,
                '--logger',"trx;LogFileName=$([IO.Path]::GetFileName($trx))",'--results-directory',$resultados)
            if ($filtroProyecto) { $argumentos += @('--filter',$filtroProyecto) }
            try {
                & dotnet @argumentos
                $codigo = $LASTEXITCODE
                if (-not (Test-Path -LiteralPath $trx)) { throw "dotnet test terminó con código $codigo y no generó TRX." }
                $cuentaPruebas = Get-ResumenTrx $trx
                $resultado = if ($codigo -eq 0 -and $cuentaPruebas.Fallidas -eq 0) { 'Correcta' } else { "Código $codigo" }
                $resumenSuites.Add([pscustomobject]@{ Suite = $nombre; Correctas = $cuentaPruebas.Correctas; Fallidas = $cuentaPruebas.Fallidas; Omitidas = $cuentaPruebas.Omitidas; Resultado = $resultado })
                if ($codigo -ne 0 -or $cuentaPruebas.Fallidas -gt 0) { $fallosEjecucion.Add($nombre) }
            } catch {
                $fallosEjecucion.Add($nombre)
                $resumenSuites.Add([pscustomobject]@{ Suite = $nombre; Correctas = 0; Fallidas = 1; Omitidas = 0; Resultado = $_.Exception.Message })
                Write-Warning $_
            }
        }
    } else {
        foreach ($proyecto in $proyectos) {
            $nombre = [IO.Path]::GetFileNameWithoutExtension($proyecto)
            $resumenSuites.Add([pscustomobject]@{ Suite = $nombre; Correctas = 0; Fallidas = 0; Omitidas = 1; Resultado = 'Omitida: falló restore/build/format' })
        }
    }

    git diff --check
    if ($LASTEXITCODE -ne 0) { $fallosEjecucion.Add('git diff --check'); Write-Warning 'git diff --check encontró errores.' }
    git diff --cached --check
    if ($LASTEXITCODE -ne 0) { $fallosEjecucion.Add('git diff --cached --check'); Write-Warning 'git diff --cached --check encontró errores.' }

    $resumenSuites | Export-Csv -NoTypeInformation -Encoding utf8 -LiteralPath (Join-Path $resultados 'Resumen.csv')
    $lineas = @($resumenSuites | ForEach-Object { "$($_.Suite): aprobadas=$($_.Correctas), fallidas=$($_.Fallidas), omitidas=$($_.Omitidas), resultado=$($_.Resultado)" })
    $resumenPruebas = @($resumenSuites | Where-Object { $_.Suite -in @('Rerum.UnitTests','Rerum.Desktop.Tests','Rerum.IntegrationTests') })
    $resumenFases = @($resumenSuites | Where-Object { $_.Suite -in @('restore','build','format') })
    $lineas += "Totales de pruebas: aprobadas=$((($resumenPruebas | Measure-Object Correctas -Sum).Sum)), fallidas=$((($resumenPruebas | Measure-Object Fallidas -Sum).Sum)), omitidas=$((($resumenPruebas | Measure-Object Omitidas -Sum).Sum))"
    $fasesCorrectas = @($resumenFases | Where-Object Resultado -eq 'Correcta').Count
    $fasesFallidas = @($resumenFases | Where-Object Fallidas -gt 0).Count
    $lineas += "Fases correctas=$fasesCorrectas; fases fallidas=$fasesFallidas"
    $lineas += "TRX y resumen: $resultados"
    $lineas | Set-Content -LiteralPath (Join-Path $resultados 'Resumen.txt') -Encoding utf8
    Get-Content -LiteralPath (Join-Path $resultados 'Resumen.txt')
    if ($fallosEjecucion.Count -gt 0) { exit 1 }
}
catch {
    $fallo = $true
    throw
}
finally {
    foreach ($nombre in $envs) {
        if ($null -eq $previos[$nombre]) { Remove-Item "Env:$nombre" -ErrorAction SilentlyContinue }
        else { [Environment]::SetEnvironmentVariable($nombre,$previos[$nombre],'Process') }
    }
    if ($fallo) { Write-Warning "La validación falló. Revisa los informes en $resultados." }
}
