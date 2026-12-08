# Ejecutar desde la raíz del repositorio en una consola interactiva.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$UsuarioOrigen,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$UsuarioMantenimiento,
    [string]$Psql = 'psql'
)

$ErrorActionPreference = 'Stop'
$ejecutable = (Get-Command $Psql -CommandType Application -ErrorAction Stop).Source
$exportar = Join-Path $PSScriptRoot 'inventario-manual/Exportar.sql'
$importar = Join-Path $PSScriptRoot 'inventario-manual/Importar.sql'
$carpeta = Join-Path ([IO.Path]::GetTempPath()) ('rerum-inventario-' + [Guid]::NewGuid().ToString('N'))
$archivos = @('productos.csv', 'codigos.csv', 'medidas.csv', 'tallas.csv', 'fechas.csv')
New-Item -ItemType Directory -Path $carpeta -ErrorAction Stop | Out-Null
Push-Location -LiteralPath $carpeta
try {
    Write-Host "Origen de solo lectura: localhost:5432/rerum. Escriba la contraseña de $UsuarioOrigen cuando psql la solicite."
    & $ejecutable -X -W -h localhost -p 5432 -U $UsuarioOrigen -d rerum -v ON_ERROR_STOP=1 -f $exportar
    if ($LASTEXITCODE -ne 0) { throw 'Falló la exportación. No se intentó importar.' }

    Write-Host "Destino: localhost:5432/rerum_pruebas_manual. Escriba la contraseña de $UsuarioMantenimiento cuando psql la solicite."
    & $ejecutable -X -W -h localhost -p 5432 -U $UsuarioMantenimiento -d rerum_pruebas_manual -v ON_ERROR_STOP=1 -f $importar
    if ($LASTEXITCODE -ne 0) { throw 'Falló la importación o su validación. Revise el primer error de psql.' }
}
finally {
    Pop-Location
    foreach ($archivo in $archivos) {
        $ruta = Join-Path $carpeta $archivo
        if ([IO.File]::Exists($ruta)) {
            Remove-Item -LiteralPath $ruta -ErrorAction Stop
        }
    }
    [IO.Directory]::Delete($carpeta)
}
