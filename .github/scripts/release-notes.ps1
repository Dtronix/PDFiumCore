<#
Writes the text of a GitHub release: our pull requests, the methods added and removed, and the commits of PDFium
since the version before. Needs the tags of both versions and a signed-in gh.

A part that cannot be made is replaced by a link and a warning, so that it never stops a release.
To see the text of an existing version: .github/scripts/release-notes.ps1 -To v162.0.8244.0 -Output notes.md
#>
param(
    # The tag of the version to describe.
    [Parameter(Mandatory)][string]$To,
    # The tag to compare with. The version before when not given.
    [string]$From,
    [string]$Repository = 'Dtronix/PDFiumCore',
    [string]$Output = 'release-notes.md',
    # GitHub refuses a release text of more than 125000 characters.
    [int]$MaxLength = 120000
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$source = 'src/PDFiumCore'
$pdfium = 'https://pdfium.googlesource.com/pdfium'

function Write-Warn($what, $problem) {
    Write-Host "::warning::Release notes: $what. $("$problem" -replace '\s+', ' ')"
}

# The PDFium branch the bindings of a version were made from, such as chromium/8244.
function Get-PdfiumBranch($tag) {
    $header = git show "${tag}:$source/PDFiumCore.cs" | Select-Object -First 4 | Out-String
    if ($header -notmatch 'chromium/\d+') { throw "No PDFium branch in the bindings of $tag" }
    $Matches[0]
}

# The public methods of a version, generated and written by hand.
function Get-Methods($tag) {
    foreach ($file in git ls-tree --name-only $tag "$source/" | Where-Object { $_ -like '*.cs' }) {
        foreach ($line in git show "${tag}:$file") {
            if ($line -match '^        public static (.+\))$') {
                $Matches[1] -replace 'global::(PDFiumCore|System)\.', '' -replace '__IntPtr', 'IntPtr'
            }
        }
    }
}

# Every commit of PDFium that is in one branch and not in the other, the newest first.
function Get-PdfiumCommits($range) {
    $next = $null
    do {
        $uri = "$range`?format=JSON&n=1000" + $(if ($next) { "&s=$next" })
        $text = Invoke-RestMethod $uri -TimeoutSec 60 -MaximumRetryCount 3 -RetryIntervalSec 5
        # The answer starts with a line that keeps browsers from running it.
        $page = $text -replace "^\)\]\}'\s*", '' | ConvertFrom-Json
        $page.log
        $next = $page.PSObject.Properties['next']?.Value
    } while ($next)
}

# A commit as a list item. Its title is shown as it is: no formatting, and no links to our issues or to users.
function Format-Commit($commit) {
    $title = ($commit.message -split "`n")[0] -replace '([\\`<>\[\]*_~])', '\$1' -replace '([#@])', '$1<!-- -->'
    "- $title ([$($commit.commit.Substring(0, 7))]($pdfium/+/$($commit.commit)))"
}

function Format-Methods($title, $methods) {
    if ($methods) { "${title}:"; ''; $methods | ForEach-Object { "- ``$_``" }; '' }
}

$ours = @()
$api = @()
$upstream = @()
$upstreamShort = @()
$changelog = ''

try {
    if (-not $From) { $From = git describe --tags --abbrev=0 --match 'v*' "$To^" }
    $changelog = "**Full Changelog**: https://github.com/$Repository/compare/$From...$To"
}
catch { Write-Warn 'the version before was not found' $_ }

if ($From) {
    try {
        $generated = gh api "repos/$Repository/releases/generate-notes" -f "tag_name=$To" -f "previous_tag_name=$From" --jq .body
        # The link to the full changelog goes to the end, and is all there is when no pull request was merged.
        $ours = @($generated | Where-Object { $_ -notmatch '^\*\*Full Changelog\*\*' })
        if (-not ($ours -match '\S')) { $ours = @() }
    }
    catch { Write-Warn 'our pull requests are missing' $_ }

    try {
        $old = @(Get-Methods $From)
        $new = @(Get-Methods $To)
        $added = @($new | Where-Object { $_ -cnotin $old })
        $removed = @($old | Where-Object { $_ -cnotin $new })
        if ($added -or $removed) {
            $api = @('## API changes', '') + @(Format-Methods 'Added' $added) + @(Format-Methods 'Removed' $removed)
        }
    }
    catch { Write-Warn 'the API changes are missing' $_ }

    try {
        $a = Get-PdfiumBranch $From
        $b = Get-PdfiumBranch $To
        if ($a -eq $b) {
            $upstream = $upstreamShort = @('## PDFium changes', '', "None, this version has the same PDFium as $From (``$b``).", '')
        }
        else {
            $range = "$pdfium/+log/refs/heads/$a..refs/heads/$b"
            $upstream = $upstreamShort = @('## PDFium changes', '', "From ``$a`` to ``$b``: [all commits]($range).", '')

            $commits = @(Get-PdfiumCommits $range)
            $intro = @('## PDFium changes', '', "From ``$a`` to ``$b``, [$($commits.Count) commits]($range).", '')
            $upstreamShort = $intro
            $rolls = @($commits | Where-Object message -Match '^Roll ')
            $changes = @($commits | Where-Object message -NotMatch '^Roll ')
            $upstream = $intro + @($changes | ForEach-Object { Format-Commit $_ }) + ''
            if ($rolls) {
                $upstream += @('<details>', "<summary>Dependency updates: $($rolls.Count)</summary>", '') +
                    @($rolls | ForEach-Object { Format-Commit $_ }) + @('', '</details>', '')
            }
        }
    }
    catch { Write-Warn 'the PDFium commits are missing' $_ }
}

function Join-Notes($parts) { (($parts -join "`n") -replace "`n{3,}", "`n`n").Trim() + "`n" }

$notes = Join-Notes ($ours + '' + $api + $upstream + $changelog)
if ($notes.Length -gt $MaxLength) {
    Write-Warn 'too long, the PDFium commits are only linked' "$($notes.Length) characters"
    $notes = Join-Notes ($ours + '' + $api + $upstreamShort + $changelog)
}
if ($notes.Length -gt $MaxLength) {
    Write-Warn 'still too long, the API changes are left out' "$($notes.Length) characters"
    $notes = Join-Notes ($ours + '' + $upstreamShort + $changelog)
}

Set-Content $Output $notes -NoNewline -Encoding utf8NoBOM
Write-Host "Release notes for $To since ${From}: $($notes.Length) characters"

# A call that failed and was replaced by a link is no failure of the script.
exit 0