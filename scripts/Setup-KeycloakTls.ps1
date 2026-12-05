$ErrorActionPreference = "Stop"
$certificateDirectory = Join-Path $PSScriptRoot "..\keycloak\certs"
New-Item -ItemType Directory -Path $certificateDirectory -Force | Out-Null
if (-not (Get-Command mkcert -ErrorAction SilentlyContinue)) {
    throw "mkcert is required. Install mkcert, then rerun this script. It installs a local development CA into the current user's trust store."
}
mkcert -install
if ($LASTEXITCODE -ne 0) { throw "mkcert could not install its development CA." }
mkcert -cert-file (Join-Path $certificateDirectory "server.crt.pem") -key-file (Join-Path $certificateDirectory "server.key.pem") localhost 127.0.0.1
if ($LASTEXITCODE -ne 0) { throw "mkcert could not create the local Keycloak certificate." }
Write-Host "Created local TLS files under keycloak/certs. These are ignored by Git; do not commit them."
