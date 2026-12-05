[CmdletBinding()]
param(
    # Explicitly replaces the permanent password with a new temporary password for both demo accounts.
    [switch]$ResetPasswords
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$envFile = Join-Path $repositoryRoot ".env"
if (-not (Test-Path -LiteralPath $envFile)) {
    throw "Create .env from .env.example and set local-only Keycloak bootstrap credentials first."
}

foreach ($line in Get-Content -LiteralPath $envFile) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)=(.*)\s*$' -and -not $Matches[1].StartsWith('#')) {
        [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], "Process")
    }
}

$port = if ($env:KEYCLOAK_HTTPS_PORT) { $env:KEYCLOAK_HTTPS_PORT } else { "8443" }
$baseUrl = "https://localhost:$port"
$realm = "agent-platform"
$tokenResponse = $null
$headers = $null

try {
    if ([string]::IsNullOrWhiteSpace($env:KEYCLOAK_BOOTSTRAP_ADMIN_USERNAME) -or [string]::IsNullOrWhiteSpace($env:KEYCLOAK_BOOTSTRAP_ADMIN_PASSWORD)) {
        throw "Keycloak bootstrap administrator credentials are not configured."
    }

    Write-Host "Authenticating to the local Keycloak administrator API..."
    try {
        $tokenResponse = Invoke-RestMethod -Method Post `
            -Uri "$baseUrl/realms/master/protocol/openid-connect/token" `
            -ContentType "application/x-www-form-urlencoded" `
            -Body @{
                grant_type = "password"
                client_id = "admin-cli"
                username = $env:KEYCLOAK_BOOTSTRAP_ADMIN_USERNAME
                password = $env:KEYCLOAK_BOOTSTRAP_ADMIN_PASSWORD
            } -ErrorAction Stop
    }
    catch {
        throw "Could not authenticate to the local Keycloak administrator API. Verify local Keycloak health and bootstrap credentials."
    }
    if ([string]::IsNullOrWhiteSpace($tokenResponse.access_token)) {
        throw "Keycloak administrator authentication did not return an access token."
    }

    $headers = @{ Authorization = "Bearer $($tokenResponse.access_token)" }
    Import-Module (Join-Path $PSScriptRoot "KeycloakDemoUserProvisioning.psm1") -Force
    $passwordProvider = {
        param($account, $isNewUser)
        if ($isNewUser) {
            return Read-Host "Enter the initial temporary password for $($account.Username)" -AsSecureString
        }
        return Read-Host "Enter the replacement temporary password for $($account.Username)" -AsSecureString
    }

    Invoke-KeycloakDemoUserProvisioning -BaseUrl $baseUrl -Realm $realm -Headers $headers -PasswordProvider $passwordProvider -ResetPasswords:$ResetPasswords
    Write-Host "Local demo profiles and permissions are synchronized. Existing passwords were preserved unless -ResetPasswords was specified."
}
finally {
    $headers = $null
    $tokenResponse = $null
    [Environment]::SetEnvironmentVariable("KEYCLOAK_BOOTSTRAP_ADMIN_PASSWORD", $null, "Process")
    [Environment]::SetEnvironmentVariable("KEYCLOAK_BOOTSTRAP_ADMIN_USERNAME", $null, "Process")
}
