#requires -Version 7
<#
.SYNOPSIS
    Prints what nuget.org knows about a package. Sends only the package id.
.EXAMPLE
    pwsh -File nuget-info.ps1 -Id Mapster
#>
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9_.-]+$')]
    [string] $Id
)

$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
$key = $Id.ToLowerInvariant()

try {
    $index = Invoke-RestMethod "https://api.nuget.org/v3/registration5-gz-semver2/$key/index.json"
}
catch {
    if ($_.Exception.Response.StatusCode -eq 404) {
        Write-Output "No package '$Id' on nuget.org. Check the spelling: look-alike names are a known attack."
        exit 1
    }
    throw
}

# Large packages keep their versions in separate pages.
$entries = foreach ($page in $index.items) {
    $items = $page.items ? $page.items : (Invoke-RestMethod $page.'@id').items
    $items.catalogEntry
}

$listed = @($entries | Where-Object { $_.listed -ne $false })
if (-not $listed) {
    Write-Output "'$Id' has no listed version."
    exit 1
}

# Registration lists versions from oldest to newest.
$stable = @($listed | Where-Object { $_.version -notmatch '-' })
$latest = $stable ? $stable[-1] : $listed[-1]

$search = Invoke-RestMethod "https://azuresearch-usnc.nuget.org/query?q=packageid:$key&prerelease=true&semVerLevel=2.0.0"
$stats = $search.data | Select-Object -First 1

$frameworks = @($latest.dependencyGroups | ForEach-Object { $_.targetFramework ? $_.targetFramework : 'any' })

$licence = if ($latest.licenseExpression) { $latest.licenseExpression }
elseif ($latest.licenseUrl) { "no SPDX expression, read $($latest.licenseUrl)" }
else { 'not declared on nuget.org, check the repository' }

[pscustomobject]@{
    Package        = $latest.id
    LatestStable   = $stable ? $latest.version : "none (latest is $($latest.version))"
    Published      = '{0:yyyy-MM-dd}' -f [datetime] $latest.published
    LatestOverall  = $listed[-1].version
    Versions       = $listed.Count
    Licence        = $licence
    Downloads      = $stats.totalDownloads
    Owners         = @($stats.owners) -join ', '
    VerifiedPrefix = [bool] $stats.verified
    Deprecated     = $latest.deprecation ? "$($latest.deprecation.reasons -join ', ') $($latest.deprecation.message)" : 'no'
    Vulnerable     = $latest.vulnerabilities ? (@($latest.vulnerabilities.advisoryUrl) -join ' ') : 'no known advisory for this version'
    Frameworks     = $frameworks ? ($frameworks -join ', ') : 'no dependency groups'
    ProjectUrl     = $latest.projectUrl
} | Format-List

'Dependencies:'
$dependencies = foreach ($group in $latest.dependencyGroups) {
    foreach ($dependency in $group.dependencies) {
        "  $($group.targetFramework ? $group.targetFramework : 'any'): $($dependency.id) $($dependency.range)"
    }
}
$dependencies ? $dependencies : '  none'
