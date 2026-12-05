Set-StrictMode -Version Latest

function Get-KeycloakDemoAccounts {
    @(
        [pscustomobject]@{
            Username = "local-user"
            Email = "local-user@agent-platform.local"
            FirstName = "Local"
            LastName = "User"
            Tenant = "local"
            Permissions = @("agent:user", "agent:respond")
            RoleName = "PlatformUser"
        },
        [pscustomobject]@{
            Username = "local-admin"
            Email = "local-admin@agent-platform.local"
            FirstName = "Local"
            LastName = "Admin"
            Tenant = "local"
            Permissions = @("agent:user", "agent:admin", "agent:respond")
            RoleName = "PlatformAdmin"
        }
    )
}

function Get-OptionalKeycloakProperty {
    [CmdletBinding()]
    param(
        [AllowNull()][object]$InputObject,
        [Parameter(Mandatory)][string]$Name
    )

    if ($null -eq $InputObject) { return $null }
    if ($InputObject -is [System.Collections.IDictionary]) {
        if ($InputObject.Contains($Name)) { return $InputObject[$Name] }
        return $null
    }

    $property = $InputObject.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function Set-KeycloakProfileProperty {
    param(
        [Parameter(Mandatory)][psobject]$InputObject,
        [Parameter(Mandatory)][string]$Name,
        [AllowNull()][object]$Value
    )

    if ($InputObject -is [System.Collections.IDictionary]) {
        $InputObject[$Name] = $Value
        return
    }

    $property = $InputObject.PSObject.Properties[$Name]
    if ($null -ne $property) { $property.Value = $Value }
    else { $InputObject | Add-Member -MemberType NoteProperty -Name $Name -Value $Value }
}

function New-KeycloakDemoUserPayload {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][psobject]$Account,
        [psobject]$ExistingUser
    )

    $attributes = @{}
    $existingAttributes = Get-OptionalKeycloakProperty -InputObject $ExistingUser -Name "attributes"
    if ($null -ne $existingAttributes) {
        if ($existingAttributes -is [System.Collections.IDictionary]) {
            foreach ($key in $existingAttributes.Keys) { $attributes[$key] = $existingAttributes[$key] }
        }
        else {
            foreach ($property in $existingAttributes.PSObject.Properties) { $attributes[$property.Name] = $property.Value }
        }
    }

    if ($attributes.ContainsKey("tenant_id")) {
        $existingTenants = @($attributes["tenant_id"])
        if ($existingTenants.Count -ne 1 -or $existingTenants[0] -cne $Account.Tenant) {
            throw "Existing demo account tenant does not match the approved local tenant. No update was applied."
        }
    }
    $attributes["tenant_id"] = @($Account.Tenant)
    $attributes["app_permissions"] = @($Account.Permissions)

    $requiredActions = @()
    if ($null -ne $ExistingUser) {
        $existingRequiredActions = Get-OptionalKeycloakProperty -InputObject $ExistingUser -Name "requiredActions"
        if ($null -ne $existingRequiredActions) {
            $requiredActions = @($existingRequiredActions | Where-Object { $_ -notin @("VERIFY_PROFILE", "UPDATE_PROFILE") })
        }
    }

    $emailVerified = $false
    $existingEmailVerified = Get-OptionalKeycloakProperty -InputObject $ExistingUser -Name "emailVerified"
    if ($null -ne $existingEmailVerified) { $emailVerified = [bool]$existingEmailVerified }
    $payload = @{
        username = $Account.Username
        email = $Account.Email
        emailVerified = $emailVerified
        firstName = $Account.FirstName
        lastName = $Account.LastName
        attributes = $attributes
        requiredActions = $requiredActions
    }
    if ($null -eq $ExistingUser) {
        $payload.enabled = $true
    }
    else {
        $existingEnabled = Get-OptionalKeycloakProperty -InputObject $ExistingUser -Name "enabled"
        if ($null -ne $existingEnabled) { $payload.enabled = [bool]$existingEnabled }
    }
    $existingUserId = Get-OptionalKeycloakProperty -InputObject $ExistingUser -Name "id"
    if (-not [string]::IsNullOrWhiteSpace([string]$existingUserId)) { $payload.id = $existingUserId }
    return $payload
}

function Should-AssignKeycloakTemporaryPassword {
    param([bool]$IsNewUser, [bool]$ResetPasswords)
    return $IsNewUser -or $ResetPasswords
}

function Ensure-KeycloakDemoUserProfileAttributes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$BaseUrl,
        [Parameter(Mandatory)][string]$Realm,
        [Parameter(Mandatory)][hashtable]$Headers
    )

    $profileUri = "$BaseUrl/admin/realms/$Realm/users/profile"
    $profile = Invoke-RestMethod -Method Get -Uri $profileUri -Headers $Headers -ErrorAction Stop
    if ($null -eq $profile -or $null -eq $profile.attributes) {
        throw "Keycloak returned an invalid user profile configuration."
    }

    $definitions = @(
        [pscustomobject]@{
            name = "tenant_id"
            displayName = "Tenant ID"
            multivalued = $false
            group = "user-metadata"
            permissions = @{ view = @("admin"); edit = @("admin") }
        },
        [pscustomobject]@{
            name = "app_permissions"
            displayName = "Application permissions"
            multivalued = $true
            group = "user-metadata"
            permissions = @{ view = @("admin"); edit = @("admin") }
        }
    )

    $profileAttributes = @($profile.attributes)
    $changed = $false
    foreach ($definition in $definitions) {
        $attribute = $null
        foreach ($profileAttribute in $profileAttributes) {
            if ($profileAttribute.name -ceq $definition.name) {
                $attribute = $profileAttribute
                break
            }
        }
        if ($null -eq $attribute) {
            $profileAttributes += $definition
            $changed = $true
            continue
        }

        $currentPermissions = Get-OptionalKeycloakProperty -InputObject $attribute -Name "permissions"
        $currentView = Get-OptionalKeycloakProperty -InputObject $currentPermissions -Name "view"
        $currentEdit = Get-OptionalKeycloakProperty -InputObject $currentPermissions -Name "edit"
        $permissionsMatch = $null -ne $currentPermissions -and
            (@($currentView) -join ",") -ceq "admin" -and
            (@($currentEdit) -join ",") -ceq "admin"
        if (-not $permissionsMatch) {
            Set-KeycloakProfileProperty -InputObject $attribute -Name "permissions" -Value @{ view = @("admin"); edit = @("admin") }
            $changed = $true
        }
        if ((Get-OptionalKeycloakProperty -InputObject $attribute -Name "multivalued") -ne $definition.multivalued) {
            Set-KeycloakProfileProperty -InputObject $attribute -Name "multivalued" -Value $definition.multivalued
            $changed = $true
        }
        if ((Get-OptionalKeycloakProperty -InputObject $attribute -Name "group") -cne $definition.group) {
            Set-KeycloakProfileProperty -InputObject $attribute -Name "group" -Value $definition.group
            $changed = $true
        }
        if ([string]::IsNullOrWhiteSpace([string](Get-OptionalKeycloakProperty -InputObject $attribute -Name "displayName"))) {
            Set-KeycloakProfileProperty -InputObject $attribute -Name "displayName" -Value $definition.displayName
            $changed = $true
        }
    }

    if ($changed) {
        Set-KeycloakProfileProperty -InputObject $profile -Name "attributes" -Value $profileAttributes
        $body = $profile | ConvertTo-Json -Depth 20 -Compress
        Invoke-RestMethod -Method Put -Uri $profileUri -Headers $Headers -ContentType "application/json; charset=utf-8" -Body $body -ErrorAction Stop | Out-Null
    }
}

function Invoke-KeycloakDemoUserProvisioning {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$BaseUrl,
        [Parameter(Mandatory)][string]$Realm,
        [Parameter(Mandatory)][hashtable]$Headers,
        [Parameter(Mandatory)][scriptblock]$PasswordProvider,
        [psobject[]]$Accounts,
        [switch]$ResetPasswords
    )

    $accountsToProvision = if ($null -eq $Accounts -or $Accounts.Count -eq 0) { Get-KeycloakDemoAccounts } else { $Accounts }
    Ensure-KeycloakDemoUserProfileAttributes -BaseUrl $BaseUrl -Realm $Realm -Headers $Headers
    foreach ($account in $accountsToProvision) {
        $escaped = [uri]::EscapeDataString($account.Username)
        $usersUri = "$BaseUrl/admin/realms/$Realm/users?username=$escaped&exact=true"
        $users = Invoke-RestMethod -Method Get -Uri $usersUri -Headers $Headers -ErrorAction Stop
        $user = @($users | Where-Object { (Get-OptionalKeycloakProperty -InputObject $_ -Name "username") -ceq $account.Username } | Select-Object -First 1)[0]
        $isNewUser = $null -eq $user
        $userId = if ($isNewUser) { $null } else { Get-OptionalKeycloakProperty -InputObject $user -Name "id" }
        if (-not $isNewUser -and [string]::IsNullOrWhiteSpace([string]$userId)) {
            throw "Keycloak returned an existing demo account without its required identifier. No update was applied."
        }
        $payload = New-KeycloakDemoUserPayload -Account $account -ExistingUser $user
        $body = $payload | ConvertTo-Json -Depth 12 -Compress

        if ($isNewUser) {
            Write-Host "Creating demo account profile: $($account.Username)"
            Invoke-RestMethod -Method Post -Uri "$BaseUrl/admin/realms/$Realm/users" -Headers $Headers -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($body)) -ErrorAction Stop | Out-Null
            $users = Invoke-RestMethod -Method Get -Uri $usersUri -Headers $Headers -ErrorAction Stop
            $user = @($users | Where-Object { (Get-OptionalKeycloakProperty -InputObject $_ -Name "username") -ceq $account.Username } | Select-Object -First 1)[0]
            if ($null -eq $user) { throw "Keycloak did not return the newly created demo account." }
            $userId = Get-OptionalKeycloakProperty -InputObject $user -Name "id"
            if ([string]::IsNullOrWhiteSpace([string]$userId)) { throw "Keycloak returned the newly created demo account without its required identifier." }
        }
        else {
            Write-Host "Updating demo account profile: $($account.Username)"
            Invoke-RestMethod -Method Put -Uri "$BaseUrl/admin/realms/$Realm/users/$userId" -Headers $Headers -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($body)) -ErrorAction Stop | Out-Null
        }

        if (Should-AssignKeycloakTemporaryPassword -IsNewUser:$isNewUser -ResetPasswords:$ResetPasswords.IsPresent) {
            $securePassword = & $PasswordProvider $account $isNewUser
            if ($null -eq $securePassword -or $securePassword -isnot [securestring]) { throw "A secure temporary password was not supplied." }
            $passwordText = $null
            $credentialBody = $null
            $credentialBytes = $null
            try {
                $passwordText = [System.Net.NetworkCredential]::new("", $securePassword).Password
                $credentialBody = @{ type = "password"; value = $passwordText; temporary = $true } | ConvertTo-Json -Compress
                $credentialBytes = [System.Text.Encoding]::UTF8.GetBytes($credentialBody)
                Invoke-RestMethod -Method Put -Uri "$BaseUrl/admin/realms/$Realm/users/$userId/reset-password" -Headers $Headers -ContentType "application/json; charset=utf-8" -Body $credentialBytes -ErrorAction Stop | Out-Null
            }
            finally {
                if ($null -ne $credentialBytes) { [Array]::Clear($credentialBytes, 0, $credentialBytes.Length) }
                $passwordText = $null
                $credentialBody = $null
                if ($null -ne $securePassword) { $securePassword.Dispose() }
            }
            Write-Host "Assigned an initial temporary password: $($account.Username)"
        }

        $role = Invoke-RestMethod -Method Get -Uri "$BaseUrl/admin/realms/$Realm/roles/$($account.RoleName)" -Headers $Headers -ErrorAction Stop
        $assignedRoles = Invoke-RestMethod -Method Get -Uri "$BaseUrl/admin/realms/$Realm/users/$userId/role-mappings/realm" -Headers $Headers -ErrorAction Stop
        if (-not ($assignedRoles | Where-Object { (Get-OptionalKeycloakProperty -InputObject $_ -Name "name") -ceq $account.RoleName })) {
            $roleBody = ConvertTo-Json -InputObject @($role) -Depth 6 -Compress
            Invoke-RestMethod -Method Post -Uri "$BaseUrl/admin/realms/$Realm/users/$userId/role-mappings/realm" -Headers $Headers -ContentType "application/json; charset=utf-8" -Body ([System.Text.Encoding]::UTF8.GetBytes($roleBody)) -ErrorAction Stop | Out-Null
        }
        Write-Host "Configured profile and explicit application permissions: $($account.Username)"
    }
}

Export-ModuleMember -Function Get-KeycloakDemoAccounts, New-KeycloakDemoUserPayload, Should-AssignKeycloakTemporaryPassword, Invoke-KeycloakDemoUserProvisioning
