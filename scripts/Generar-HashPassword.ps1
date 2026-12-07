<#
.SYNOPSIS
    Genera un hash PBKDF2-HMAC-SHA256 para una contraseña de RERUM.

.DESCRIPTION
    Usa el formato PBKDF2-SHA256:<iteraciones>:<sal-base64>:<hash-base64>.
    La sal es aleatoria de 128 bits y el hash de 256 bits. El resultado se
    pasa a database/05_usuarios.sql con -v admin_hash=... o
    -v presidente_hash=....

    No guarde la contraseña ni el hash en el repositorio.

.PARAMETER Password
    Contraseña temporal. Si se omite, se solicita de forma segura.

.EXAMPLE
    $hash = .\scripts\Generar-HashPassword.ps1
    psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 `
      -v admin_hash="$hash" -v presidente_hash="$hash" `
      -f database/05_usuarios.sql
#>
[CmdletBinding()]
param(
    [string] $Password
)

$ErrorActionPreference = 'Stop'

if (-not $Password) {
    $seguro = Read-Host -AsSecureString -Prompt 'Contraseña temporal'
    $puntero = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguro)
    try {
        $Password = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($puntero)
    }
    finally {
        [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($puntero)
    }
}

if ($Password.Length -lt 12) {
    throw 'La contraseña debe tener al menos 12 caracteres.'
}

$iteraciones = 600000
$sal = New-Object byte[] 16
$azar = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $azar.GetBytes($sal)
}
finally {
    $azar.Dispose()
}

$derivador = [System.Security.Cryptography.Rfc2898DeriveBytes]::new(
    $Password,
    $sal,
    $iteraciones,
    [System.Security.Cryptography.HashAlgorithmName]::SHA256
)
try {
    $hash = $derivador.GetBytes(32)
}
finally {
    $derivador.Dispose()
}

$salBase64 = [Convert]::ToBase64String($sal)
$hashBase64 = [Convert]::ToBase64String($hash)
"PBKDF2-SHA256:${iteraciones}:${salBase64}:${hashBase64}"
