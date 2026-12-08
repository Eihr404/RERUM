[CmdletBinding()]
param(
    [ValidateSet('win-x64')]
    [string] $Runtime = 'win-x64',
    [string] $Salida = 'artifacts\servidor'
)

$ErrorActionPreference = 'Stop'
$raiz = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$destino = if ([IO.Path]::IsPathRooted($Salida)) {
    [IO.Path]::GetFullPath($Salida)
}
else {
    [IO.Path]::GetFullPath((Join-Path $raiz $Salida))
}
$proyecto = Join-Path $raiz 'src\Rerum.Server\Rerum.Server.csproj'

if (-not $destino.StartsWith($raiz, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'La carpeta de salida debe quedar dentro del repositorio.'
}

dotnet publish $proyecto --configuration Release --runtime $Runtime --self-contained true `
    --output $destino -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:MSBuildEnableWorkloadResolver=false
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish terminó con código $LASTEXITCODE."
}

Write-Host "Servidor publicado en: $destino"
Write-Host 'No contiene la base de datos, credenciales ni certificado TLS.'
