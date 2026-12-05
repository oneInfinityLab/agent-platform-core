$modulePath = Join-Path $PSScriptRoot "..\KeycloakDemoUserProvisioning.psm1"
Import-Module $modulePath -Force

Describe "Keycloak demo user profile and permission definitions" {
    It "defines the exact local-user profile and application permissions" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $account.Email | Should Be "local-user@agent-platform.local"
        $account.FirstName | Should Be "Local"
        $account.LastName | Should Be "User"
        $account.Tenant | Should Be "local"
        (@($account.Permissions) -join ",") | Should Be "agent:user,agent:respond"
        $account.RoleName | Should Be "PlatformUser"
    }

    It "defines the exact local-admin profile and application permissions" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-admin"
        $account.Email | Should Be "local-admin@agent-platform.local"
        $account.FirstName | Should Be "Local"
        $account.LastName | Should Be "Admin"
        $account.Tenant | Should Be "local"
        (@($account.Permissions) -join ",") | Should Be "agent:user,agent:admin,agent:respond"
        $account.RoleName | Should Be "PlatformAdmin"
    }

    It "handles an existing user representation with no attributes property under StrictMode" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $existing = [pscustomobject]@{ id = "user-no-attributes"; username = "local-user" }

        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing

        (@($payload.attributes.tenant_id) -join ",") | Should Be "local"
        (@($payload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:respond"
        $payload.id | Should Be "user-no-attributes"
        $payload.requiredActions.Count | Should Be 0
        $payload.emailVerified | Should Be $false
    }

    It "handles an existing user with an empty attributes object" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $existing = [pscustomobject]@{ id = "user-empty-attributes"; attributes = [pscustomobject]@{} }

        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing

        (@($payload.attributes.tenant_id) -join ",") | Should Be "local"
        (@($payload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:respond"
    }

    It "preserves unrelated existing attributes while replacing the application permission list" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-admin"
        $existing = [pscustomobject]@{
            attributes = @{ tenant_id = @("local"); app_permissions = @("agent:user", "agent:old"); department = @("demo"); locale = @("en") }
        }

        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing

        (@($payload.attributes.department) -join ",") | Should Be "demo"
        (@($payload.attributes.locale) -join ",") | Should Be "en"
        (@($payload.attributes.tenant_id) -join ",") | Should Be "local"
        (@($payload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:admin,agent:respond"
    }

    It "replaces existing application permissions with the exact local-user allowlist" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $existing = [pscustomobject]@{
            attributes = @{ tenant_id = @("local"); app_permissions = @("agent:admin", "agent:user", "agent:respond", "agent:old") }
        }

        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing

        (@($payload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:respond"
    }

    It "prepares complete profile fields, exact app permissions, and preserves unrelated attributes" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $existing = [pscustomobject]@{
            id = "user-1"; emailVerified = $true; requiredActions = @("UPDATE_PASSWORD", "VERIFY_PROFILE", "UPDATE_PROFILE", "CONFIGURE_TOTP")
            attributes = @{ tenant_id = @("local"); app_permissions = @("stale"); locale = @("en") }
        }
        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing
        $payload.email | Should Be "local-user@agent-platform.local"
        $payload.firstName | Should Be "Local"
        $payload.lastName | Should Be "User"
        $payload.emailVerified | Should Be $true
        (@($payload.attributes.tenant_id) -join ",") | Should Be "local"
        (@($payload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:respond"
        (@($payload.attributes.locale) -join ",") | Should Be "en"
        (@($payload.requiredActions) -join ",") | Should Be "UPDATE_PASSWORD,CONFIGURE_TOTP"
        $payload.ContainsKey("realmRoles") | Should Be $false
    }

    It "refuses to rewrite a demo account owned by a different tenant" {
        $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"
        $existing = [pscustomobject]@{ attributes = @{ tenant_id = @("other") } }
        $exceptionMessage = $null
        try {
            New-KeycloakDemoUserPayload -Account $account -ExistingUser $existing | Out-Null
        }
        catch {
            $exceptionMessage = $_.Exception.Message
        }
        $exceptionMessage | Should Be "Existing demo account tenant does not match the approved local tenant. No update was applied."
    }
}

Describe "Temporary password assignment policy" {
    It "assigns a temporary password only for creation or an explicit reset" {
        (Should-AssignKeycloakTemporaryPassword -IsNewUser $true -ResetPasswords $false) | Should Be $true
        (Should-AssignKeycloakTemporaryPassword -IsNewUser $false -ResetPasswords $false) | Should Be $false
        (Should-AssignKeycloakTemporaryPassword -IsNewUser $false -ResetPasswords $true) | Should Be $true
    }
}

Describe "Keycloak managed demo-user profile attributes" {
    InModuleScope KeycloakDemoUserProvisioning {
        It "adds only admin-managed tenant and multivalued permission attributes while preserving the existing profile" {
            $script:testProfile = [pscustomobject]@{
                attributes = @([pscustomobject]@{ name = "username"; displayName = '${username}'; permissions = @{ view = @("admin", "user"); edit = @("admin", "user") } })
                groups = @([pscustomobject]@{ name = "user-metadata"; displayHeader = "User metadata" })
            }
            $script:capturedProfile = $null
            Mock Invoke-RestMethod {
                if ($Method -eq "Get" -and $Uri -match "/users/profile$") { return $script:testProfile }
                if ($Method -eq "Put" -and $Uri -match "/users/profile$") {
                    $script:capturedProfile = $Body | ConvertFrom-Json
                    return $script:capturedProfile
                }
                throw "Unexpected mocked Keycloak profile operation."
            }

            Ensure-KeycloakDemoUserProfileAttributes -BaseUrl "https://localhost:8443" -Realm "agent-platform" -Headers @{}

            $names = @($script:capturedProfile.attributes | ForEach-Object name)
            ($names -contains "username") | Should Be $true
            ($names -contains "tenant_id") | Should Be $true
            ($names -contains "app_permissions") | Should Be $true
            $script:capturedProfile.groups[0].name | Should Be "user-metadata"
            $tenant = $script:capturedProfile.attributes | Where-Object name -eq "tenant_id"
            $permissions = $script:capturedProfile.attributes | Where-Object name -eq "app_permissions"
            (@($tenant.permissions.view) -join ",") | Should Be "admin"
            (@($tenant.permissions.edit) -join ",") | Should Be "admin"
            (@($permissions.permissions.view) -join ",") | Should Be "admin"
            (@($permissions.permissions.edit) -join ",") | Should Be "admin"
            $tenant.multivalued | Should Be $false
            $permissions.multivalued | Should Be $true
        }

        It "does not send an update when required managed attributes already match the secure profile" {
            $script:testProfile = [pscustomobject]@{
                attributes = @(
                    [pscustomobject]@{ name = "tenant_id"; displayName = "Tenant ID"; group = "user-metadata"; multivalued = $false; permissions = @{ view = @("admin"); edit = @("admin") } },
                    [pscustomobject]@{ name = "app_permissions"; displayName = "Application permissions"; group = "user-metadata"; multivalued = $true; permissions = @{ view = @("admin"); edit = @("admin") } }
                )
                groups = @()
            }
            $script:unexpectedProfilePut = $null
            Mock Invoke-RestMethod {
                if ($Method -eq "Get") { return $script:testProfile }
                if ($Method -eq "Put") { $script:unexpectedProfilePut = $Body; return $null }
                throw "Unexpected mocked Keycloak profile method."
            }

            Ensure-KeycloakDemoUserProfileAttributes -BaseUrl "https://localhost:8443" -Realm "agent-platform" -Headers @{}

            $script:unexpectedProfilePut | Should Be $null
        }
    }
}

Describe "Existing Keycloak users are updated without duplicate creation or password reset" {
    InModuleScope KeycloakDemoUserProvisioning {
        It "preserves a disabled user's state while updating profile and permissions without changing credentials or realm roles" {
            $script:testUser = [pscustomobject]@{
                id = "user-1"; username = "local-user"; enabled = $false; emailVerified = $true
                requiredActions = @("UPDATE_PASSWORD", "VERIFY_PROFILE")
                attributes = @{ tenant_id = @("local"); app_permissions = @("agent:user", "agent:respond"); custom = @("preserve") }
            }
            $script:testProfile = [pscustomobject]@{
                attributes = @([pscustomobject]@{ name = "username"; displayName = '${username}'; permissions = @{ view = @("admin", "user"); edit = @("admin", "user") } })
                groups = @([pscustomobject]@{ name = "user-metadata"; displayHeader = "User metadata" })
            }
            $script:capturedPayload = $null
            $script:capturedProfile = $null
            Mock Invoke-RestMethod {
                if ($Method -eq "Get" -and $Uri -match "/users/profile$") { return $script:testProfile }
                if ($Method -eq "Put" -and $Uri -match "/users/profile$") {
                    $script:capturedProfile = $Body | ConvertFrom-Json
                    return $script:capturedProfile
                }
                if ($Method -eq "Get" -and $Uri -match "/users\?username=") { return ,$script:testUser }
                if ($Method -eq "Put" -and $Uri -match "/users/user-1$") {
                    $script:capturedPayload = [System.Text.Encoding]::UTF8.GetString($Body) | ConvertFrom-Json
                    return $null
                }
                if ($Method -eq "Get" -and $Uri -match "/roles/PlatformUser$") { return [pscustomobject]@{ id = "role-1"; name = "PlatformUser" } }
                if ($Method -eq "Get" -and $Uri -match "/role-mappings/realm$") { return @([pscustomobject]@{ name = "PlatformUser" }) }
                throw "Unexpected mocked Keycloak operation."
            }
            $passwordProvider = { throw "Existing accounts must not request a password without explicit reset." }
            $account = Get-KeycloakDemoAccounts | Where-Object Username -eq "local-user"

            Invoke-KeycloakDemoUserProvisioning -BaseUrl "https://localhost:8443" -Realm "agent-platform" -Headers @{} -PasswordProvider $passwordProvider -Accounts @($account)

            Assert-MockCalled Invoke-RestMethod -Times 0 -ParameterFilter { $Method -eq "Post" -and $Uri -match "/users$" }
            Assert-MockCalled Invoke-RestMethod -Times 0 -ParameterFilter { $Uri -match "reset-password" }
            $script:capturedPayload.enabled | Should Be $false
            $script:capturedPayload.email | Should Be "local-user@agent-platform.local"
            (@($script:capturedPayload.attributes.app_permissions) -join ",") | Should Be "agent:user,agent:respond"
            (@($script:capturedPayload.attributes.custom) -join ",") | Should Be "preserve"
            (@($script:capturedPayload.requiredActions) -join ",") | Should Be "UPDATE_PASSWORD"
            (@($script:capturedProfile.attributes | Where-Object name -eq "app_permissions").permissions.edit -join ",") | Should Be "admin"
        }
    }
}
