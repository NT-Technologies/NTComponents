<#
.SYNOPSIS
Packs NTComponents.Templates, creates an app for each framework, and checks it end to end.

.DESCRIPTION
Installs the packed template into a throwaway template hive, creates and builds each app with warnings as errors, then
registers, confirms, signs in, edits the profile, and signs out over plain HTTP. No browser or JavaScript is involved, so
the account pages must work as static server-rendered forms.

Run "npm ci" and "npm run build:ts:release" first, because the script packs NTComponents.
#>
param(
    [string[]]$Framework = @('net10.0', 'net11.0'),
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$packageVersion = '0.0.0-template-test'
$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) "ntcomponents-template-$([Guid]::NewGuid().ToString('N'))"
$feedDirectory = Join-Path $temporaryDirectory 'feed'
$hiveDirectory = Join-Path $temporaryDirectory 'hive'

function Invoke-DotNet {
    $output = & dotnet @args 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args -join ' ') failed:`n$($output -join [Environment]::NewLine)"
    }
}

function Assert-Contains([string]$Content, [string]$Expected, [string]$Step) {
    if (-not $Content.Contains($Expected)) {
        throw "$Step did not return '$Expected':`n$Content"
    }
}

function Get-Page([string]$Path) {
    [System.Net.WebUtility]::HtmlDecode((Invoke-WebRequest "$baseUrl$Path" -WebSession $session).Content)
}

# Loads the page, then posts the form that owns $Handler with its hidden fields, as a browser without JavaScript would.
function Submit-Form([string]$Path, [string]$Handler, [hashtable]$Fields) {
    $page = (Invoke-WebRequest "$baseUrl$Path" -WebSession $session).Content
    if ($page.Contains('<!--Blazor:')) {
        throw "$Path rendered an interactive component."
    }

    $form = [regex]::Matches($page, '(?s)<form.*?</form>').Value | Where-Object { $_.Contains("value=`"$Handler`"") -or $_.Contains("action=`"$Handler`"") } | Select-Object -First 1
    if (-not $form) {
        throw "$Path has no '$Handler' form."
    }

    $body = @{}
    foreach ($field in [regex]::Matches($form, '<input[^>]*type="hidden"[^>]*>').Value) {
        $name = [regex]::Match($field, 'name="([^"]*)"').Groups[1].Value
        $body[$name] = [System.Net.WebUtility]::HtmlDecode([regex]::Match($field, 'value="([^"]*)"').Groups[1].Value)
    }
    foreach ($name in $Fields.Keys) {
        if (-not $form.Contains("name=`"$name`"")) {
            throw "$Path has no native field named '$name'."
        }
        $body[$name] = $Fields[$name]
    }

    $target = if ($Handler.StartsWith('/')) { $Handler } else { $Path }
    [System.Net.WebUtility]::HtmlDecode((Invoke-WebRequest "$baseUrl$target" -Method Post -Body $body -WebSession $session).Content)
}

New-Item -ItemType Directory -Path $feedDirectory | Out-Null
$previousPackages = $env:NUGET_PACKAGES
try {
    foreach ($project in 'NTComponents', 'NTComponents.Templates') {
        Invoke-DotNet pack (Join-Path $PSScriptRoot "$project/$project.csproj") --configuration $Configuration --output $feedDirectory "-p:PackageVersion=$packageVersion"
    }
    Invoke-DotNet new install (Join-Path $feedDirectory "NTComponents.Templates.$packageVersion.nupkg") --debug:custom-hive $hiveDirectory

    # The test version is the same on every run, so it must not reach the machine's shared package cache.
    $env:NUGET_PACKAGES = Join-Path $temporaryDirectory 'packages'
    [System.IO.File]::WriteAllText((Join-Path $temporaryDirectory 'nuget.config'), @"
<configuration>
  <packageSources>
    <clear />
    <add key="template-test" value="$([System.Security.SecurityElement]::Escape($feedDirectory))" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@)

    foreach ($targetFramework in $Framework) {
        # A hyphen makes the project name differ from its namespace.
        $name = "Template-$($targetFramework.Replace('.', ''))"
        $appDirectory = Join-Path $temporaryDirectory $name
        Invoke-DotNet new ntblazor --name $name --output $appDirectory --framework $targetFramework --no-restore --debug:custom-hive $hiveDirectory
        Invoke-DotNet build $appDirectory --configuration $Configuration -warnaserror

        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        $listener.Start()
        $baseUrl = "http://localhost:$($listener.LocalEndpoint.Port)"
        $listener.Stop()

        $log = Join-Path $temporaryDirectory "$name.log"
        $assembly = Join-Path $appDirectory "bin/$Configuration/$targetFramework/$name.dll"
        $app = Start-Process dotnet -ArgumentList "`"$assembly`"", '--urls', $baseUrl, '--environment', 'Development' -WorkingDirectory $appDirectory -RedirectStandardOutput $log -RedirectStandardError "$log.err" -PassThru
        try {
            for ($attempt = 0; -not (Select-String -LiteralPath $log -SimpleMatch 'Application started' -Quiet); $attempt++) {
                if ($app.HasExited -or $attempt -ge 60) {
                    throw 'The app did not start.'
                }
                Start-Sleep -Milliseconds 500
            }

            $session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
            $email = 'ada@example.com'
            $password = "Aa1!$([Guid]::NewGuid().ToString('N'))"

            $page = Submit-Form '/Account/Register' 'register' @{ 'Input.Email' = 'not an email'; 'Input.Password' = $password; 'Input.ConfirmPassword' = 'different' }
            Assert-Contains $page 'The Email field is not a valid e-mail address.' 'Registering with an invalid email'
            Assert-Contains $page 'The password and confirmation password do not match.' 'Registering with mismatched passwords'

            $page = Submit-Form '/Account/Register' 'register' @{ 'Input.Email' = $email; 'Input.Password' = 'aaaaaa'; 'Input.ConfirmPassword' = 'aaaaaa' }
            Assert-Contains $page "Passwords must have at least one digit ('0'-'9')." 'Registering with a weak password'

            $page = Submit-Form '/Account/Register' 'register' @{ 'Input.Email' = $email; 'Input.Password' = $password; 'Input.ConfirmPassword' = $password }
            $confirmation = [regex]::Match($page, 'href="(http[^"]*/Account/ConfirmEmail[^"]*)"').Groups[1].Value
            Assert-Contains (Get-Page ([Uri]$confirmation).PathAndQuery) 'Thank you for confirming your email.' 'Confirming the email'

            $page = Submit-Form '/Account/Login' 'login' @{ 'Input.Email' = $email; 'Input.Password' = 'wrong' }
            Assert-Contains $page 'Invalid login attempt.' 'Signing in with a wrong password'

            $page = Submit-Form '/Account/Login' 'login' @{ 'Input.Email' = $email; 'Input.Password' = $password; 'Input.RememberMe' = 'true' }
            Assert-Contains $page 'Log out' 'Signing in'

            $page = Submit-Form '/Account/Manage' 'profile' @{ 'Input.PhoneNumber' = '555-0100' }
            Assert-Contains $page 'Your profile has been updated' 'Saving the profile'
            Assert-Contains $page 'value="555-0100"' 'Saving the profile'

            Assert-Contains (Get-Page '/orders') '<!--Blazor:{"type":"server"' 'The orders page'

            $page = Submit-Form '/' '/Account/Logout' @{}
            Assert-Contains $page 'Register' 'Signing out'
            Assert-Contains (Get-Page '/Account/Manage') 'Forgot your password?' 'Opening the profile after signing out'
        }
        catch {
            throw "$name failed: $_`n$(Get-Content -LiteralPath $log, "$log.err" -Raw)"
        }
        finally {
            if (-not $app.HasExited) {
                $app.Kill($true)
                $app.WaitForExit()
            }
        }

        Write-Host "Verified the ntblazor template on $targetFramework."
    }
}
finally {
    $env:NUGET_PACKAGES = $previousPackages
    Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
}
