#Requires -Version 5.1
[CmdletBinding(DefaultParameterSetName = 'Draft')]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$')]
    [string]$Version,

    [Parameter(Mandatory = $true, ParameterSetName = 'Local')]
    [switch]$LocalOnly,

    [Parameter(Mandatory = $true, ParameterSetName = 'Publish')]
    [switch]$Publish,

    [string]$UnityPath
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$build = Join-Path $root 'Builds/FlightLab'
$output = Join-Path $root 'docs/releases'
$archive = Join-Path $output "FlightLab-$Version-Windows-x64.zip"

function Assert-ReleaseOwner {
    param([string]$GitHubCli, [string]$Owner)

    $login = & $GitHubCli api --hostname github.com user --jq '.login'
    if ($LASTEXITCODE -ne 0 -or !$login) {
        throw "Nao foi possivel confirmar a conta do GitHub. Execute gh auth login --hostname github.com como $Owner."
    }
    if ($login -ine $Owner) {
        throw "Conta autenticada: $login. Somente $Owner pode criar releases oficiais com este script."
    }
}

& git -C $root check-ref-format "refs/tags/$Version"
if ($LASTEXITCODE -ne 0) {
    throw "Versao invalida para uma tag do Git: $Version"
}
if (Test-Path -LiteralPath $archive) {
    throw "Ja existe um ZIP para esta versao: $archive. Use outra versao ou mova o arquivo anterior."
}

$tar = (Get-Command tar.exe -CommandType Application).Source
$mapPaths = @()
$mapRoot = Join-Path $root 'maps'
if (Test-Path -LiteralPath $mapRoot -PathType Container) {
    foreach ($manifest in Get-ChildItem -LiteralPath $mapRoot -Filter map.json -File -Recurse | Sort-Object FullName) {
        $map = Get-Content -LiteralPath $manifest.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($map.compatibility.target -ne 'Windows64') {
            Write-Warning "Ignorando pacote sem alvo Windows64: $($manifest.FullName)"
            continue
        }
        $pack = $manifest.Directory.FullName
        $relative = $pack.Substring($root.Length + 1).Replace('\', '/')
        if ($map.schemaVersion -ne 1 -or
            !(Test-Path -LiteralPath (Join-Path $pack 'credits.json') -PathType Leaf) -or
            !(Test-Path -LiteralPath (Join-Path $pack 'bundles') -PathType Container)) {
            throw "MapPack incompleto ou incompativel: $relative"
        }
        foreach ($bundle in $map.bundles) {
            if ($bundle.path -cnotmatch '^bundles/[a-z0-9_-]+\.bundle$') {
                throw "Caminho de bundle invalido em ${relative}: $($bundle.path)"
            }
            $file = Get-Item -LiteralPath (Join-Path $pack $bundle.path) -ErrorAction SilentlyContinue
            if (!$file -or $file.PSIsContainer -or $file.Length -ne $bundle.byteSize) {
                throw "Bundle ausente ou incompleto: $relative/$($bundle.path)"
            }
        }
        if (!$map.bundles -or !$map.tiles) {
            throw "MapPack sem blocos ou bundles: $relative"
        }
        $mapPaths += @("$relative/map.json", "$relative/credits.json", "$relative/bundles")
        Write-Host "MapPack: $($map.displayName) ($($map.mapVersion))"
    }
}

if (!$LocalOnly) {
    $gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
    if (!$gh) {
        throw 'Instale o GitHub CLI e execute gh auth login, ou use -LocalOnly para gerar apenas o ZIP.'
    }
    $owner = 'Hfriggi'
    $repo = "$owner/lowPolyAirCombat"
    Assert-ReleaseOwner -GitHubCli $gh.Source -Owner $owner

    $remote = & git -C $root remote get-url origin
    if ($LASTEXITCODE -ne 0 -or
        $remote -notmatch '^(?:https://github\.com/|ssh://git@github\.com/|git@github\.com:)(?<repo>[\w.-]+/[\w.-]+?)(?:\.git)?/?$' -or
        $Matches.repo -ine $repo) {
        throw "O remote origin precisa apontar para github.com/$repo, nao para um fork."
    }
    $changes = & git -C $root status --porcelain
    if ($LASTEXITCODE -ne 0 -or $changes) {
        throw 'Para associar a release ao codigo da build, primeiro faca commit e push das alteracoes, ou use -LocalOnly.'
    }
    $commit = & git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0) {
        throw 'Nao foi possivel identificar o commit da build.'
    }
    & $gh.Source api --hostname github.com "repos/$repo/git/commits/$commit" --silent
    if ($LASTEXITCODE -ne 0) {
        throw "O GitHub nao confirmou o commit $commit em $repo. Verifique o login e o push."
    }
    $tagRef = "refs/tags/$Version"
    $remoteTag = & git -C $root ls-remote --tags origin $tagRef "${tagRef}^{}"
    if ($LASTEXITCODE -ne 0) {
        throw "Nao foi possivel verificar a tag $Version no origin."
    }
    if ($remoteTag) {
        $tagCommit = (($remoteTag | Select-Object -Last 1) -split '\s+')[0]
        if ($tagCommit -ne $commit) {
            throw "A tag $Version ja aponta para outro commit. Escolha outra versao."
        }
    }
}

if (!$UnityPath) {
    $versionLine = Get-Content -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') |
        Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1
    $unityVersion = ($versionLine -split ':', 2)[1].Trim()
    $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$unityVersion/Editor/Unity.exe"
}
if (!(Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
    throw 'Editor Unity nao encontrado. Informe -UnityPath com o caminho do Unity.exe.'
}

New-Item -ItemType Directory -Path $output -Force | Out-Null
$log = Join-Path $output "FlightLab-$Version.build.log"
$editorArgs = @('-batchmode', '-quit', '-projectPath', ('"' + $root + '"'),
    '-executeMethod', 'LowPolyAirCombat.Editor.FlightLabSetup.BuildWindows', '-logFile', ('"' + $log + '"'))
Write-Host 'Gerando a build oficial do FlightLab...'
$process = Start-Process -FilePath $UnityPath -ArgumentList $editorArgs -WorkingDirectory $root -WindowStyle Hidden -PassThru -Wait
if ($process.ExitCode -ne 0) {
    throw "O Unity nao concluiu a build. Consulte $log. Se o jogo ou o Editor estiver aberto, feche-o e tente novamente."
}
foreach ($required in @('FlightLab.exe', 'UnityPlayer.dll', 'FlightLab_Data')) {
    if (!(Test-Path -LiteralPath (Join-Path $build $required))) {
        throw "A build oficial esta incompleta: $required"
    }
}

$buildEntries = @(Get-ChildItem -LiteralPath $build -Force |
    Where-Object { $_.Name -notlike '*_BackUpThisFolder_ButDontShipItWithYourGame' -and $_.Name -ne 'maps' } |
    Select-Object -ExpandProperty Name)
$temporary = Join-Path $output ('.' + [guid]::NewGuid().ToString('N') + '.zip')
try {
    $tarArgs = @('-a', '-c', '-f', $temporary, '-C', $build) + $buildEntries
    if ($mapPaths.Count -gt 0) {
        $tarArgs += @('-C', $root) + $mapPaths
    }
    & $tar @tarArgs
    if ($LASTEXITCODE -ne 0) {
        throw 'Falha ao compactar a build e os mapas.'
    }
    [IO.File]::Move($temporary, $archive)
} finally {
    if (Test-Path -LiteralPath $temporary) {
        Remove-Item -LiteralPath $temporary
    }
}
Write-Host "ZIP jogavel: $archive"

if (!$LocalOnly) {
    if ((Get-Item -LiteralPath $archive).Length -ge 2GB) {
        throw 'O ZIP ficou com 2 GiB ou mais. O GitHub Releases exige arquivos menores que 2 GiB.'
    }
    $releaseArgs = @('release', 'create', $Version, $archive, '--repo', "github.com/$repo", '--target', $commit,
        '--title', "FlightLab $Version", '--prerelease', '--notes',
        'Windows x64: extraia todo o ZIP e abra FlightLab.exe. Os MapPacks incluidos ficam em maps/ ao lado do executavel.')
    if ($remoteTag) { $releaseArgs += '--verify-tag' }
    if (!$Publish) { $releaseArgs += '--draft' }
    Assert-ReleaseOwner -GitHubCli $gh.Source -Owner $owner
    & $gh.Source @releaseArgs
    if ($LASTEXITCODE -ne 0) {
        throw "O GitHub nao concluiu a release. O ZIP foi preservado em $archive. Verifique a aba Releases antes de tentar novamente."
    }
}
