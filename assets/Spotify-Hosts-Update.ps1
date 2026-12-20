<#
.SYNOPSIS
    Автоматически находит живой прокси-IP для Spotify и прописывает его в hosts.

.DESCRIPTION
    Прокси-адреса для Spotify в hosts регулярно «отлетают». Скрипт:
      1. Параллельно (за ~4 секунды) проверяет текущий IP и все известные адреса:
         candidates.txt, адреса, найденные раньше, и встроенный список.
      2. Если ни один не работает — ищет свежие адреса онлайн: обсуждения Spotify
         в GitHub Discussions у Flowseal, hosts-файл dns.malw.link, DNS-сервисы обхода.
      3. Проверяет каждый адрес настоящим HTTPS-запросом к Spotify с проверкой
         сертификата (подменяющий трафик прокси не пройдёт).
      4. Записывает лучший IP в hosts (свой блок между маркерами), делает
         резервную копию и сбрасывает кэш DNS.
      5. Ведёт статистику: адреса, которые долго не работают, убирает из
         candidates.txt, а найденные онлайн рабочие — дописывает туда.

.PARAMETER Install       Скопировать в C:\ProgramData\SpotifyHostsAuto и создать задачу в Планировщике.
.PARAMETER Uninstall     Удалить задачу и папку C:\ProgramData\SpotifyHostsAuto.
.PARAMETER Remove        Убрать все строки Spotify из hosts.
.PARAMETER ProbeOnly     Только проверить адреса, ничего не менять.
.PARAMETER Force         Искать лучший IP, даже если текущий работает.
.PARAMETER Online        Сразу искать адреса онлайн, даже если известные работают.
.PARAMETER RestartSpotify  Перезапустить Spotify, если hosts изменился.
.PARAMETER IpCount       Сколько лучших IP записать (1–3).
.PARAMETER IntervalHours Период автопроверки для -Install.
.PARAMETER TimeoutSec    Сколько ждать ответа от одного адреса (по умолчанию 4 с).
#>
[CmdletBinding()]
param(
    [switch]$Install,
    [switch]$Uninstall,
    [switch]$Remove,
    [switch]$ProbeOnly,
    [switch]$Force,
    [switch]$Online,
    [switch]$RestartSpotify,
    [switch]$NoPause,
    [ValidateRange(1, 3)][int]$IpCount = 1,
    [ValidateRange(1, 24)][int]$IntervalHours = 3,
    [ValidateRange(2, 15)][int]$TimeoutSec = 4
)

$ErrorActionPreference = 'Stop'
$Stopwatch = [Diagnostics.Stopwatch]::StartNew()

# ============================== НАСТРОЙКИ ==============================

$HostsPath  = Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'
$InstallDir = Join-Path $env:ProgramData 'SpotifyHostsAuto'
$TaskName   = 'Spotify Hosts Auto-Update'
$BlockBegin = '# >>> spotify-hosts-auto BEGIN (managed by Spotify-Hosts-Update.ps1) >>>'
$BlockEnd   = '# <<< spotify-hosts-auto END <<<'

# Домены, которые уводим на прокси. С этим списком у тебя заработали плейлисты,
# AI DJ и обложки. ap-*.spotify.com НЕ добавляем специально: им нужен порт 4070
# на настоящих серверах Spotify. i.scdn.co тоже нет — через прокси он таймаутился.
$Domains = @(
    'accounts.scdn.co', 'accounts.spotify.com', 'aet.spotify.com', 'api-partner.spotify.com',
    'api.spotify.com', 'apresolve.spotify.com', 'clienttoken.spotify.com', 'login5.spotify.com',
    'login.app.spotify.com', 'open.spotify.com', 'www.spotify.com', 'spotify.com',
    'www-growth.scdn.co', 'encore.scdn.co',
    'spclient.wg.spotify.com', 'gew1-spclient.spotify.com', 'gew4-spclient.spotify.com',
    'gue1-spclient.spotify.com', 'guc3-spclient.spotify.com', 'gae2-spclient.spotify.com',
    'dealer.spotify.com', 'gew1-dealer.spotify.com', 'gew4-dealer.spotify.com',
    'gue1-dealer.spotify.com', 'guc3-dealer.spotify.com',
    'dealer.g2.spotify.com', 'gew1-dealer.g2.spotify.com', 'gew4-dealer.g2.spotify.com',
    'gue1-dealer.g2.spotify.com', 'guc3-dealer.g2.spotify.com',
    'spotifycdn.com', 'spotifycdn.net', 'open-exp.spotifycdn.com', 'audio-fa.scdn.co',
    'audio-fa-tls13.spotifycdn.com', 'audio4-fa.scdn.co', 'heads-fa.scdn.co',
    'heads-fa-tls13.spotifycdn.com', 'i-lo.scdn.co', 'image-cdn-fa.spotifycdn.com',
    'pickasso.spotifycdn.com', 'seed-mix-image.spotifycdn.com', 'seektables.scdn.co',
    't.scdn.co', 'mosaic.scdn.co', 'canvaz.scdn.co', 'lineup-images.scdn.co',
    'daily-mix.scdn.co', 'thisis-images.spotifycdn.com', 'podz-content.spotifycdn.com',
    'mrkt.spotifycdn.com', 'charts-images.scdn.co', 'concerts.spotifycdn.com',
    'wap.spotifycdn.com', 'web-sdk-assets.spotifycdn.com'
)

# По этим доменам проверяем, что прокси реально пропускает Spotify.
$KeyDomains      = @('apresolve.spotify.com', 'api.spotify.com', 'login5.spotify.com',
                     'gue1-spclient.spotify.com', 'accounts.spotify.com')
$CriticalDomains = @('apresolve.spotify.com', 'api.spotify.com', 'login5.spotify.com')

# Настоящий сервер Spotify — для контрольной проверки «а интернет вообще работает?».
$RealSpotifyIp = '35.186.224.24'

$BuiltinCandidates = @(
    '37.230.192.51', '45.155.204.190', '103.27.157.38', '185.246.223.127', '95.182.120.241',
    '45.144.176.208', '89.169.39.185', '134.0.118.88', '185.87.51.182', '204.12.192.222',
    '143.20.64.55', '179.254.166.174', '159.194.200.33'
)

# ---- Онлайн-источники (используются, только если известные адреса не работают) ----
$FlowsealRepo         = 'https://github.com/Flowseal/zapret-discord-youtube'
$FlowsealSearchUrl    = "$FlowsealRepo/discussions?discussions_q=spotify"
$FlowsealKnownThreads = @(12444, 15717, 5552, 13728, 4634, 7693)   # известные темы про Spotify
$FlowsealMaxThreads   = 6                                            # сколько свежих тем из поиска читать
$OnlineHostsSources   = @('https://raw.githubusercontent.com/ImMALWARE/dns.malw.link/master/hosts')
$DnsSources           = @('111.88.96.54', '111.88.96.55', '179.254.166.171', '164.5.224.81', 'dns.geohide.ru')
$OnlineTimeoutSec     = 6

# Правило удаления мёртвых адресов: не меньше N неудач подряд, растянутых минимум на D дней,
# причём неудача засчитывается, только если в том же запуске какой-то другой адрес работал
# (иначе это проблема сети/zapret, а не адреса). Мёртвый адрес перепроверяется раз в неделю.
$DeadAfterFails   = 3
$DeadAfterDays    = 2
$DeadRetryDays    = 7

# Настоящие серверы Spotify / Google / CDN — это НЕ прокси.
$ExcludedPrefixes = @('35.186.', '34.', '104.154.', '104.199.', '146.75.', '151.101.',
                      '199.232.', '2.16.', '2.17.', '2.18.', '2.19.', '23.')

$SpotifyHostRegex = '(?i)(^|\.)(spotify\.com|spotify\.net|scdn\.co|spotifycdn\.com|spotifycdn\.net)$'

# ============================ СЛУЖЕБНОЕ ============================

$ScriptDir = $PSScriptRoot
if (-not $ScriptDir) { $ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path }
$LogDir    = Join-Path $ScriptDir 'logs'
$LogFile   = Join-Path $LogDir 'update.log'
$BackupDir = Join-Path $ScriptDir 'backup'
$CandFile  = Join-Path $ScriptDir 'candidates.txt'
$StateFile = Join-Path $ScriptDir 'state.json'
$IsSystem  = [Security.Principal.WindowsIdentity]::GetCurrent().IsSystem
$Curl      = Join-Path $env:SystemRoot 'System32\curl.exe'
if (-not (Test-Path $Curl)) { $Curl = 'curl.exe' }

function Write-Log {
    param([string]$Message, [string]$Color = 'Gray')
    $line = '{0:yyyy-MM-dd HH:mm:ss}  {1}' -f (Get-Date), $Message
    try { Write-Host $Message -ForegroundColor $Color } catch {}
    try {
        if (-not (Test-Path $LogDir)) { New-Item -ItemType Directory -Path $LogDir -Force | Out-Null }
        Add-Content -Path $LogFile -Value $line -Encoding UTF8
        if ((Get-Item $LogFile).Length -gt 400KB) {
            Get-Content -Path $LogFile -Encoding UTF8 | Select-Object -Last 1500 | Set-Content -Path $LogFile -Encoding UTF8
        }
    } catch {}
}

function Exit-Script([int]$Code) {
    Write-Log ('Время работы: {0:N1} с' -f $Stopwatch.Elapsed.TotalSeconds) 'DarkGray'
    if (-not $NoPause -and -not $IsSystem -and [Environment]::UserInteractive) {
        Write-Host ''
        try { [void](Read-Host 'Нажми Enter, чтобы закрыть окно') } catch {}
    }
    exit $Code
}

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal $id).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Test-CandidateIp([string]$Ip) {
    if ($Ip -notmatch '^\d{1,3}(\.\d{1,3}){3}$') { return $false }
    $addr = $null
    if (-not [Net.IPAddress]::TryParse($Ip, [ref]$addr)) { return $false }
    $b = $addr.GetAddressBytes()
    if ($b[0] -eq 0 -or $b[0] -eq 10 -or $b[0] -eq 127 -or $b[0] -ge 224) { return $false }
    if ($b[0] -eq 169 -and $b[1] -eq 254) { return $false }
    if ($b[0] -eq 172 -and $b[1] -ge 16 -and $b[1] -le 31) { return $false }
    if ($b[0] -eq 192 -and $b[1] -eq 168) { return $false }
    if ($b[0] -eq 100 -and $b[1] -ge 64 -and $b[1] -le 127) { return $false }
    foreach ($p in $script:ExcludedPrefixes) { if ($Ip.StartsWith($p)) { return $false } }
    return $true
}

# Вытаскивает IP из строк вида «IP домен-spotify» — из hosts-файла или HTML страницы GitHub.
function Get-SpotifyIpsFromText([string]$Text) {
    if (-not $Text) { return ,@() }
    $t = $Text -replace '(?i)<br\s*/?>', "`n"
    $t = $t -replace '<[^>]+>', ' '
    $t = [System.Net.WebUtility]::HtmlDecode($t)
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($m in [regex]::Matches($t, '(?<![\d.])(\d{1,3}(?:\.\d{1,3}){3})[ \t\u00A0]+([A-Za-z0-9][A-Za-z0-9.\-]*)')) {
        $ip = $m.Groups[1].Value; $h = $m.Groups[2].Value.TrimEnd('.')
        if ($h -match $SpotifyHostRegex -and -not $found.Contains($ip)) { $found.Add($ip) }
    }
    return ,$found.ToArray()
}

# ----------------------------- состояние -----------------------------

function Read-State {
    $s = @{}
    if (Test-Path $StateFile) {
        try {
            $j = [IO.File]::ReadAllText($StateFile) | ConvertFrom-Json
            if ($j.ips) {
                foreach ($p in $j.ips.PSObject.Properties) {
                    $e = @{}
                    foreach ($q in $p.Value.PSObject.Properties) { $e[$q.Name] = $q.Value }
                    $s[$p.Name] = $e
                }
            }
        } catch { Write-Log "state.json повреждён, начинаю статистику заново." 'DarkYellow' }
    }
    return $s
}

function Save-State($State) {
    try {
        $obj = [ordered]@{ updated = (Get-Date).ToString('s'); ips = $State }
        $json = $obj | ConvertTo-Json -Depth 5
        [IO.File]::WriteAllText($StateFile, $json, (New-Object System.Text.UTF8Encoding($false)))
    } catch { Write-Log "Не удалось сохранить state.json: $($_.Exception.Message)" 'DarkYellow' }
}

function Get-DaysSince($Iso) {
    if (-not $Iso) { return 99999 }
    try {
        if ($Iso -is [datetime]) { $d = $Iso }
        else { $d = [datetime]::ParseExact("$Iso", 's', [Globalization.CultureInfo]::InvariantCulture) }
        return ((Get-Date) - $d).TotalDays
    } catch { return 99999 }
}

function Test-IsDead($State, [string]$Ip) {
    if (-not $State.ContainsKey($Ip)) { return $false }
    $e = $State[$Ip]
    return ($e['dead'] -eq $true -and (Get-DaysSince $e['deadSince']) -lt $DeadRetryDays)
}

# ----------------------------- hosts -----------------------------

function Get-HostsLines {
    if (Test-Path $HostsPath) { return [string[]][IO.File]::ReadAllLines($HostsPath) }
    return [string[]]@()
}

function Get-CurrentBlockIps([string[]]$Lines) {
    $ips = New-Object System.Collections.Generic.List[string]
    $inBlock = $false
    foreach ($l in $Lines) {
        if ($l -eq $BlockBegin) { $inBlock = $true; continue }
        if ($l -eq $BlockEnd) { $inBlock = $false; continue }
        if ($inBlock -and $l -match '^\s*(\d{1,3}(?:\.\d{1,3}){3})\s+\S') {
            if (-not $ips.Contains($Matches[1])) { $ips.Add($Matches[1]) }
        }
    }
    if ($ips.Count -eq 0) {
        foreach ($l in $Lines) {
            if ($l -match '^\s*(\d{1,3}(?:\.\d{1,3}){3})\s+(\S+)') {
                $ip = $Matches[1]; $h = $Matches[2]
                if ($h -match $SpotifyHostRegex -and $ip -ne '0.0.0.0' -and $ip -ne '127.0.0.1' -and -not $ips.Contains($ip)) { $ips.Add($ip) }
            }
        }
    }
    return ,$ips.ToArray()
}

function Remove-SpotifyEntries([string[]]$Lines) {
    $res = New-Object System.Collections.Generic.List[string]
    $inBlock = $false
    foreach ($l in $Lines) {
        if ($l -eq $BlockBegin) { $inBlock = $true; continue }
        if ($l -eq $BlockEnd) { $inBlock = $false; continue }
        if ($inBlock) { continue }
        $t = $l.Trim()
        if ($t -match '^#\s*(Spotify \(|NOTE: ap-\*\.spotify)') { continue }
        if ($t -match '^(\d{1,3}(?:\.\d{1,3}){3})\s+(\S+)') {
            $ip = $Matches[1]; $h = $Matches[2]
            if ($h -match $SpotifyHostRegex -and $ip -ne '0.0.0.0' -and $ip -ne '127.0.0.1') { continue }
        }
        $res.Add($l)
    }
    while ($res.Count -gt 0 -and [string]::IsNullOrWhiteSpace($res[$res.Count - 1])) { $res.RemoveAt($res.Count - 1) }
    if ($res.Count -eq 0) {
        $res.Add('# localhost name resolution is handled within DNS itself.')
        $res.Add('#	127.0.0.1       localhost')
        $res.Add('#	::1             localhost')
    }
    return ,$res.ToArray()
}

function New-SpotifyBlock([string[]]$Ips) {
    $b = New-Object System.Collections.Generic.List[string]
    $b.Add($BlockBegin)
    $b.Add(('# updated {0:yyyy-MM-dd HH:mm}; ip: {1}' -f (Get-Date), ($Ips -join ', ')))
    foreach ($ip in $Ips) { foreach ($d in $Domains) { $b.Add("$ip $d") } }
    $b.Add($BlockEnd)
    return ,$b.ToArray()
}

function Save-Hosts([string[]]$Lines) {
    if (-not (Test-Path $BackupDir)) { New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null }
    if (Test-Path $HostsPath) {
        Copy-Item -Path $HostsPath -Destination (Join-Path $BackupDir ('hosts_{0:yyyyMMdd_HHmmss}.bak' -f (Get-Date))) -Force
        Get-ChildItem -Path $BackupDir -Filter 'hosts_*.bak' | Sort-Object LastWriteTime -Descending |
            Select-Object -Skip 10 | Remove-Item -Force -ErrorAction SilentlyContinue
    }
    $wasReadOnly = $false
    $item = Get-Item -Path $HostsPath -ErrorAction SilentlyContinue
    if ($item -and $item.IsReadOnly) { $item.IsReadOnly = $false; $wasReadOnly = $true }
    $text = ($Lines -join "`r`n") + "`r`n"
    $enc = New-Object System.Text.UTF8Encoding($false)
    for ($i = 1; $i -le 5; $i++) {
        try { [IO.File]::WriteAllText($HostsPath, $text, $enc); break }
        catch { if ($i -eq 5) { throw }; Start-Sleep -Milliseconds 800 }
    }
    if ($wasReadOnly) { (Get-Item -Path $HostsPath).IsReadOnly = $true }
}

function Clear-Dns {
    try { Clear-DnsClientCache -ErrorAction Stop } catch {}
    & ipconfig.exe /flushdns | Out-Null
}

# ----------------------------- candidates.txt -----------------------------

function Read-CandidatesFile {
    $list = New-Object System.Collections.Generic.List[string]
    if (Test-Path $CandFile) {
        foreach ($line in [IO.File]::ReadAllLines($CandFile)) {
            $t = ($line -split '#')[0]
            foreach ($m in [regex]::Matches($t, '\b\d{1,3}(?:\.\d{1,3}){3}\b')) {
                if (-not $list.Contains($m.Value)) { $list.Add($m.Value) }
            }
        }
    }
    return ,$list.ToArray()
}

# Мёртвые адреса комментирует (не стирает — видно историю), новые рабочие дописывает.
function Update-CandidatesFile([string[]]$DeadIps, $NewGood) {
    if ((-not $DeadIps -or $DeadIps.Count -eq 0) -and (-not $NewGood -or $NewGood.Count -eq 0)) { return }
    $lines = New-Object System.Collections.Generic.List[string]
    if (Test-Path $CandFile) { foreach ($l in [IO.File]::ReadAllLines($CandFile)) { $lines.Add($l) } }
    $today = Get-Date -Format 'yyyy-MM-dd'
    $removed = @()
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $code = ($lines[$i] -split '#')[0]
        foreach ($ip in $DeadIps) {
            if ($code -match ('(^|[^\d.])' + [regex]::Escape($ip) + '($|[^\d.])')) {
                $lines[$i] = "# [не работал $DeadAfterDays+ дн., убран $today] " + $lines[$i].Trim()
                $removed += $ip
                break
            }
        }
    }
    $existing = Read-CandidatesFile
    $added = @()
    foreach ($g in $NewGood) {
        if ($existing -notcontains $g.Ip) {
            $lines.Add(('{0,-18} # найден {1}: {2}' -f $g.Ip, $today, $g.Source))
            $added += $g.Ip
        }
    }
    if ($removed.Count -or $added.Count) {
        [IO.File]::WriteAllLines($CandFile, $lines.ToArray(), (New-Object System.Text.UTF8Encoding($true)))
        if ($removed.Count) { Write-Log "candidates.txt: убраны мёртвые — $($removed -join ', ')" 'DarkYellow' }
        if ($added.Count)   { Write-Log "candidates.txt: добавлены новые рабочие — $($added -join ', ')" 'Green' }
    }
}

# ----------------------------- параллельная проверка -----------------------------

$script:CurlParallel = $false
function Initialize-Curl {
    try {
        $v = (& $Curl --version 2>$null | Select-Object -First 1)
        $script:CurlVersionLine = "$v"
        if ("$v" -match '^curl (\d+)\.(\d+)') {
            $maj = [int]$Matches[1]; $min = [int]$Matches[2]
            $script:CurlParallel = ($maj -gt 7 -or ($maj -eq 7 -and $min -ge 68))
        }
    } catch { $script:CurlVersionLine = 'curl не найден' }
}

function Start-CurlProcess([string[]]$CurlArgs) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $Curl
    $psi.Arguments = (($CurlArgs | ForEach-Object {
        if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
    }) -join ' ')
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    # curl пишет сообщения Schannel в ANSI-кодировке Windows (cp1251), иначе будут кракозябры.
    try { $psi.StandardOutputEncoding = [Text.Encoding]::Default } catch {}
    return [System.Diagnostics.Process]::Start($psi)
}

function Get-CurlBaseArgs {
    $maxTime = $TimeoutSec
    if (-not $script:CurlParallel) { $maxTime = [math]::Max(2, [math]::Floor($TimeoutSec / 2)) }
    $a = @('-s', '--ssl-no-revoke', '--connect-timeout', "$maxTime", '--max-time', "$maxTime",
           '-w', 'RES %{http_code} %{time_total} %{exitcode} %{url_effective} %{errormsg}\n')
    if ($script:CurlParallel) { $a += @('-Z', '--parallel-immediate', '--parallel-max', '10') }
    return ,$a
}

# Разбор строк «RES код время exitcode url сообщение» в словарь host -> {Code, Time, Err}.
function ConvertFrom-CurlOutput([string]$Text) {
    $map = @{}
    foreach ($line in ($Text -split "`r?`n")) {
        if ($line -notmatch '^RES ') { continue }
        $tok = $line.Trim() -split ' '
        if ($tok.Count -lt 3) { continue }
        $urlIdx = -1
        for ($k = 3; $k -lt $tok.Count; $k++) { if ($tok[$k] -match '^https?://') { $urlIdx = $k; break } }
        if ($urlIdx -lt 0) { continue }
        $h = ([uri]$tok[$urlIdx]).Host
        $t = 99.0
        [void][double]::TryParse($tok[2], [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$t)
        $exit = ''; if ($urlIdx -gt 3) { $exit = $tok[3] }
        $msg = ''; if ($tok.Count -gt $urlIdx + 1) { $msg = ($tok[($urlIdx + 1)..($tok.Count - 1)] -join ' ') }
        $err = ''; if ($tok[1] -eq '000') { $err = "curl $exit"; if ($msg) { $err += ": $msg" } }
        $map[$h] = [pscustomobject]@{ Code = $tok[1]; Time = $t; Err = $err }
    }
    return $map
}

# Проверяет все IP одновременно + контрольный запрос к настоящему Spotify. Занимает ~TimeoutSec.
function Invoke-ProbeBatch([string[]]$Ips) {
    $base = Get-CurlBaseArgs
    $jobs = @()
    foreach ($ip in $Ips) {
        $a = @($base)
        foreach ($d in $KeyDomains) { $a += @('--resolve', "$($d):443:$ip") }
        foreach ($d in $KeyDomains) { $a += @('-o', 'NUL', "https://$d/") }
        try { $jobs += [pscustomobject]@{ Ip = $ip; Proc = (Start-CurlProcess $a) } } catch {}
    }
    $da = @($base) + @('--resolve', "apresolve.spotify.com:443:$RealSpotifyIp", '-o', 'NUL', 'https://apresolve.spotify.com/')
    $direct = $null
    try { $direct = Start-CurlProcess $da } catch {}

    $limitMs = ($TimeoutSec * 1000) + 1000
    if (-not $script:CurlParallel) { $limitMs = ([math]::Max(2, [math]::Floor($TimeoutSec / 2)) * 1000 * $KeyDomains.Count) + 1000 }
    $deadline = [DateTime]::UtcNow.AddMilliseconds($limitMs)

    $results = @()
    foreach ($j in $jobs) {
        $left = [int][math]::Max(0, ($deadline - [DateTime]::UtcNow).TotalMilliseconds)
        if (-not $j.Proc.WaitForExit($left)) { try { $j.Proc.Kill() } catch {} }
        $out = ''; try { $out = $j.Proc.StandardOutput.ReadToEnd() } catch {}
        $map = ConvertFrom-CurlOutput $out

        $ok = @(); $times = @(); $detail = @(); $firstErr = ''
        foreach ($d in $KeyDomains) {
            $code = '000'
            if ($map.ContainsKey($d)) {
                $code = $map[$d].Code
                if ($code -ne '000') { $ok += $d; $times += $map[$d].Time }
                elseif (-not $firstErr) { $firstErr = $map[$d].Err }
            }
            $detail += ('{0}={1}' -f ($d -replace '\.spotify\.com$', ''), $code)
        }
        if ($map.Count -eq 0 -and -not $firstErr) { $firstErr = 'нет ответа за отведённое время' }
        $avg = 99.0
        if ($times.Count) { $avg = [math]::Round((($times | Measure-Object -Average).Average), 2) }
        $results += [pscustomobject]@{
            Ip       = $j.Ip
            Score    = $ok.Count
            Full     = ($ok.Count -eq $KeyDomains.Count)
            Critical = (-not @($CriticalDomains | Where-Object { $ok -notcontains $_ }))
            AvgSec   = $avg
            Detail   = ($detail -join ' ')
            Error    = $firstErr
            Source   = ''
        }
    }

    $directInfo = [pscustomobject]@{ Ok = $false; Info = 'не удалось запустить curl' }
    if ($direct) {
        $left = [int][math]::Max(0, ($deadline - [DateTime]::UtcNow).TotalMilliseconds)
        if (-not $direct.WaitForExit($left)) { try { $direct.Kill() } catch {} }
        $out = ''; try { $out = $direct.StandardOutput.ReadToEnd() } catch {}
        $m = ConvertFrom-CurlOutput $out
        if ($m.ContainsKey('apresolve.spotify.com')) {
            $r = $m['apresolve.spotify.com']
            $directInfo = [pscustomobject]@{ Ok = ($r.Code -ne '000'); Info = ("HTTP $($r.Code) $($r.Err)").Trim() }
        } else {
            $directInfo = [pscustomobject]@{ Ok = $false; Info = 'нет ответа' }
        }
    }
    return [pscustomobject]@{ Results = $results; Direct = $directInfo }
}

function Write-ProbeResults($Results) {
    foreach ($r in $Results) {
        $color = 'DarkGray'; if ($r.Full) { $color = 'Green' } elseif ($r.Critical) { $color = 'Yellow' }
        $time = '    -'; if ($r.Score -gt 0) { $time = '{0,4}s' -f $r.AvgSec }
        Write-Log ("  {0,-16} {1}/{2} {3}  {4}  [{5}]" -f $r.Ip, $r.Score, $KeyDomains.Count, $time, $r.Detail, $r.Source) $color
        if ($r.Score -lt $KeyDomains.Count -and $r.Error) { Write-Log ('                   причина: ' + $r.Error) 'DarkGray' }
    }
}

# ----------------------------- онлайн-источники -----------------------------

# Запускает несколько скрипт-блоков параллельно, ждёт не дольше TimeoutMs.
function Invoke-Parallel($Items, [int]$TimeoutMs) {
    if (-not $Items -or @($Items).Count -eq 0) { return @() }
    $pool = [runspacefactory]::CreateRunspacePool(1, [math]::Min(16, @($Items).Count))
    $pool.Open()
    $jobs = @()
    foreach ($it in $Items) {
        $ps = [powershell]::Create()
        $ps.RunspacePool = $pool
        [void]$ps.AddScript($it.Script).AddArgument($it.Arg)
        $jobs += [pscustomobject]@{ Item = $it; PS = $ps; Handle = $ps.BeginInvoke() }
    }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $TimeoutMs -and @($jobs | Where-Object { -not $_.Handle.IsCompleted }).Count) {
        Start-Sleep -Milliseconds 100
    }
    $out = @()
    foreach ($j in $jobs) {
        $val = $null
        if ($j.Handle.IsCompleted) {
            try { $val = @($j.PS.EndInvoke($j.Handle) | ForEach-Object { "$_" }) -join "`n" } catch {}
            try { $j.PS.Dispose() } catch {}
        } else {
            try { [void]$j.PS.BeginStop($null, $null) } catch {}
        }
        $out += [pscustomobject]@{ Kind = $j.Item.Kind; Name = $j.Item.Name; Output = $val; Done = $j.Handle.IsCompleted }
    }
    try { [void]$pool.BeginClose($null, $null) } catch {}
    return $out
}

$SbWeb = {
    param($url)
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $r = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 6 -UserAgent 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)'
        $c = $r.Content
        if ($c -is [byte[]]) { $c = [Text.Encoding]::UTF8.GetString($c) }
        $c
    } catch { 'ERROR: ' + $_.Exception.Message }
}
$SbDnsProxy = {
    param($srv)
    foreach ($d in @('api.spotify.com', 'login5.spotify.com')) {
        try {
            Resolve-DnsName -Name $d -Server $srv -Type A -DnsOnly -QuickTimeout -ErrorAction Stop |
                Where-Object { $_.Type -eq 'A' -and $_.IPAddress } | ForEach-Object { $_.IPAddress }
        } catch { break }
    }
}

function Get-OnlineCandidates {
    $found = [ordered]@{}   # ip -> source
    $flowThreads = New-Object System.Collections.Generic.List[int]
    foreach ($n in $FlowsealKnownThreads) { $flowThreads.Add($n) }

    $items = @()
    $items += [pscustomobject]@{ Kind = 'flowsearch'; Name = 'Flowseal: поиск'; Script = $SbWeb; Arg = $FlowsealSearchUrl }
    foreach ($n in $FlowsealKnownThreads) {
        $items += [pscustomobject]@{ Kind = 'flow'; Name = "Flowseal #$n"; Script = $SbWeb; Arg = "$FlowsealRepo/discussions/$n" }
    }
    foreach ($u in $OnlineHostsSources) {
        $items += [pscustomobject]@{ Kind = 'hosts'; Name = ([uri]$u).Host; Script = $SbWeb; Arg = $u }
    }
    if (Get-Command Resolve-DnsName -ErrorAction SilentlyContinue) {
        foreach ($s in $DnsSources) { $items += [pscustomobject]@{ Kind = 'dns'; Name = "DNS $s"; Script = $SbDnsProxy; Arg = $s } }
    }

    $res = Invoke-Parallel $items ($OnlineTimeoutSec * 1000)
    $newThreads = @()
    foreach ($r in $res) {
        if (-not $r.Done) { Write-Log "  $($r.Name): не ответил за $OnlineTimeoutSec с" 'DarkGray'; continue }
        if ($r.Output -and $r.Output.StartsWith('ERROR:')) { Write-Log "  $($r.Name): $($r.Output)" 'DarkGray'; continue }
        switch ($r.Kind) {
            'flowsearch' {
                foreach ($m in [regex]::Matches("$($r.Output)", '/Flowseal/zapret-discord-youtube/discussions/(\d+)')) {
                    $n = [int]$m.Groups[1].Value
                    if (-not $flowThreads.Contains($n) -and $newThreads.Count -lt $FlowsealMaxThreads) { $flowThreads.Add($n); $newThreads += $n }
                }
                Write-Log "  Flowseal: в поиске найдено новых тем про Spotify — $($newThreads.Count)" 'DarkGray'
            }
            'dns' {
                $ips = @("$($r.Output)" -split "`n" | Where-Object { $_ -match '^\d' } | Select-Object -Unique)
                foreach ($ip in $ips) { if (-not $found.Contains($ip)) { $found[$ip] = $r.Name } }
                if ($ips.Count) { Write-Log "  $($r.Name) -> $($ips -join ', ')" 'DarkGray' }
            }
            default {
                $ips = Get-SpotifyIpsFromText $r.Output
                foreach ($ip in $ips) { if (-not $found.Contains($ip)) { $found[$ip] = $r.Name } }
                Write-Log "  $($r.Name): адресов Spotify — $($ips.Count)" 'DarkGray'
            }
        }
    }

    if ($newThreads.Count) {
        $items2 = @($newThreads | ForEach-Object {
            [pscustomobject]@{ Kind = 'flow'; Name = "Flowseal #$_"; Script = $SbWeb; Arg = "$FlowsealRepo/discussions/$_" } })
        foreach ($r in (Invoke-Parallel $items2 ($OnlineTimeoutSec * 1000))) {
            if (-not $r.Done -or ($r.Output -and $r.Output.StartsWith('ERROR:'))) { continue }
            $ips = Get-SpotifyIpsFromText $r.Output
            foreach ($ip in $ips) { if (-not $found.Contains($ip)) { $found[$ip] = $r.Name } }
            Write-Log "  $($r.Name): адресов Spotify — $($ips.Count)" 'DarkGray'
        }
    }
    return $found
}

# ----------------------------- прочее -----------------------------

function Restart-SpotifyApp {
    $procs = @(Get-Process -Name 'Spotify' -ErrorAction SilentlyContinue)
    if ($procs.Count -eq 0) { Write-Log 'Spotify не запущен — просто открой его.' 'Cyan'; return }
    $path = $null
    foreach ($p in $procs) { try { if ($p.Path) { $path = $p.Path; break } } catch {} }
    $procs | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    try {
        if ($path -and $path -match 'WindowsApps') {
            Start-Process explorer.exe 'shell:AppsFolder\SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify'
        } elseif ($path) {
            Start-Process explorer.exe "`"$path`""
        } else { throw 'path unknown' }
        Write-Log 'Spotify перезапущен.' 'Cyan'
    } catch {
        Write-Log 'Spotify закрыт — открой его заново вручную.' 'Cyan'
    }
}

function Install-AutoTask {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    $target = Join-Path $InstallDir 'Spotify-Hosts-Update.ps1'
    if ((Resolve-Path $ScriptDir).Path.TrimEnd('\') -ne (Resolve-Path $InstallDir).Path.TrimEnd('\')) {
        Copy-Item -Path $PSCommandPath -Destination $target -Force
        if (Test-Path $CandFile) { Copy-Item -Path $CandFile -Destination (Join-Path $InstallDir 'candidates.txt') -Force }
        if (Test-Path $StateFile) { Copy-Item -Path $StateFile -Destination (Join-Path $InstallDir 'state.json') -Force }
    }
    $action  = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument (
        "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$target`" -NoPause -IpCount $IpCount")
    $tLogon  = New-ScheduledTaskTrigger -AtLogOn
    $tLogon.Delay = 'PT1M'
    $tRepeat = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(10) `
                   -RepetitionInterval (New-TimeSpan -Hours $IntervalHours) -RepetitionDuration (New-TimeSpan -Days 3650)
    $sysName = (New-Object Security.Principal.SecurityIdentifier 'S-1-5-18').Translate([Security.Principal.NTAccount]).Value
    $princ   = New-ScheduledTaskPrincipal -UserId $sysName -LogonType ServiceAccount -RunLevel Highest
    $set     = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
                   -ExecutionTimeLimit (New-TimeSpan -Minutes 15) -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger @($tLogon, $tRepeat) -Principal $princ `
        -Settings $set -Description 'Проверяет прокси-IP Spotify в hosts и меняет на живой, если текущий отвалился.' -Force | Out-Null
    Write-Log "Автообновление установлено: задача «$TaskName» (при входе в систему и каждые $IntervalHours ч)." 'Green'
    Write-Log "Скрипт, candidates.txt и журнал: $InstallDir" 'Green'
}

function Uninstall-AutoTask {
    if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
        Write-Log "Задача «$TaskName» удалена." 'Green'
    } else {
        Write-Log 'Задачи автообновления нет.' 'Gray'
    }
    if ((Test-Path $InstallDir) -and ($ScriptDir.TrimEnd('\') -ne $InstallDir.TrimEnd('\'))) {
        Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# ============================== ЗАПУСК ==============================

if (-not $ProbeOnly -and -not (Test-Admin)) {
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    foreach ($k in $PSBoundParameters.Keys) {
        $v = $PSBoundParameters[$k]
        if ($v -is [switch]) { if ($v.IsPresent) { $argList += "-$k" } }
        else { $argList += "-$k"; $argList += "$v" }
    }
    try {
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argList | Out-Null
        exit 0
    } catch {
        Write-Host 'Нужны права администратора (hosts — системный файл). Подтверди запрос UAC.' -ForegroundColor Red
        Exit-Script 1
    }
}

try {
    Write-Log '=== Spotify hosts: проверка ===' 'White'

    if ($Uninstall) { Uninstall-AutoTask }
    if ($Remove) {
        Save-Hosts (Remove-SpotifyEntries (Get-HostsLines))
        Clear-Dns
        Write-Log 'Строки Spotify удалены из hosts, кэш DNS сброшен.' 'Green'
    }
    if ($Uninstall -or $Remove) { Exit-Script 0 }
    if ($Install) { Install-AutoTask }

    Initialize-Curl
    $state      = Read-State
    $hostsLines = Get-HostsLines
    $currentIps = Get-CurrentBlockIps $hostsLines
    $hasOurBlock = $hostsLines -contains $BlockBegin
    if ($currentIps.Count) { Write-Log "Сейчас в hosts: $($currentIps -join ', ')" }

    # ---------- 1. Быстрая проверка всех известных адресов разом ----------
    $sources = [ordered]@{}
    foreach ($ip in $currentIps)              { if (-not $sources.Contains($ip)) { $sources[$ip] = 'текущий в hosts' } }
    foreach ($ip in (Read-CandidatesFile))    { if (-not $sources.Contains($ip)) { $sources[$ip] = 'candidates.txt' } }
    foreach ($ip in $state.Keys)              { if (-not $sources.Contains($ip) -and $state[$ip]['lastOk']) { $sources[$ip] = 'найден ранее' } }
    foreach ($ip in $BuiltinCandidates)       { if (-not $sources.Contains($ip)) { $sources[$ip] = 'встроенный список' } }

    $toProbe = @(); $skippedDead = 0
    foreach ($ip in $sources.Keys) {
        if (-not (Test-CandidateIp $ip)) { continue }
        if ((Test-IsDead $state $ip) -and ($currentIps -notcontains $ip)) { $skippedDead++; continue }
        $toProbe += $ip
    }
    $note = ''; if ($skippedDead) { $note = " (ещё $skippedDead давно мёртвых пропущено)" }
    Write-Log "Проверяю одновременно адресов: $($toProbe.Count)$note..."

    $batch   = Invoke-ProbeBatch $toProbe
    $results = @($batch.Results)
    foreach ($r in $results) { $r.Source = $sources[$r.Ip] }
    $direct  = $batch.Direct
    Write-ProbeResults $results

    $best = @($results | Where-Object { $_.Critical } |
              Sort-Object -Property @{ Expression = 'Score'; Descending = $true }, @{ Expression = 'AvgSec'; Descending = $false })
    $onlineFound = @()

    # ---------- 2. Онлайн-поиск — только если ничего не нашли (или попросили -Online) ----------
    if ($best.Count -eq 0 -or $Online) {
        if ($best.Count -eq 0) { Write-Log 'Известные адреса не работают — ищу свежие онлайн (Flowseal Discussions и др.)...' 'Yellow' }
        else { Write-Log 'Ищу свежие адреса онлайн...' }
        $onlineMap = Get-OnlineCandidates
        $newIps = @()
        foreach ($ip in $onlineMap.Keys) {
            if ($toProbe -contains $ip) { continue }
            if (-not (Test-CandidateIp $ip)) { continue }
            if (Test-IsDead $state $ip) { continue }
            $newIps += $ip
        }
        if ($newIps.Count) {
            Write-Log "Новых адресов: $($newIps.Count). Проверяю..."
            $batch2 = Invoke-ProbeBatch $newIps
            $res2 = @($batch2.Results)
            foreach ($r in $res2) { $r.Source = $onlineMap[$r.Ip] }
            Write-ProbeResults $res2
            $results += $res2
            $onlineFound = @($res2 | Where-Object { $_.Critical })
            if (-not $direct.Ok) { $direct = $batch2.Direct }
        } else {
            Write-Log 'Новых адресов онлайн не нашлось.' 'DarkYellow'
        }
        $best = @($results | Where-Object { $_.Critical } |
                  Sort-Object -Property @{ Expression = 'Score'; Descending = $true }, @{ Expression = 'AvgSec'; Descending = $false })
    }

    # ---------- 3. Статистика: кто жив, кто умер ----------
    $now = (Get-Date).ToString('s')
    $anyOk = $best.Count -gt 0
    $newDead = @()
    if (-not $ProbeOnly) {
        foreach ($r in $results) {
            if (-not $state.ContainsKey($r.Ip)) { $state[$r.Ip] = @{ src = $r.Source; first = $now; fails = 0 } }
            $e = $state[$r.Ip]
            if ($r.Critical) {
                $e['fails'] = 0; $e['streakStart'] = $null; $e['lastOk'] = $now; $e['dead'] = $false; $e['deadSince'] = $null
            } elseif ($anyOk) {
                # Неудачу засчитываем, только если другой адрес в этом же запуске работал.
                $e['fails'] = [int]$e['fails'] + 1
                if (-not $e['streakStart']) { $e['streakStart'] = $now }
                $e['lastFail'] = $now
                if ($e['fails'] -ge $DeadAfterFails -and (Get-DaysSince $e['streakStart']) -ge $DeadAfterDays -and $e['dead'] -ne $true) {
                    $e['dead'] = $true; $e['deadSince'] = $now; $newDead += $r.Ip
                }
            }
        }
        Save-State $state
        $goodOnline = @($onlineFound | ForEach-Object { [pscustomobject]@{ Ip = $_.Ip; Source = $_.Source } })
        try { Update-CandidatesFile $newDead $goodOnline } catch { Write-Log "Не удалось обновить candidates.txt: $($_.Exception.Message)" 'DarkYellow' }
    }

    # ---------- 4. Ничего не работает — объясняем почему ----------
    if ($best.Count -eq 0) {
        Write-Log ''
        Write-Log 'Диагностика:' 'White'
        Write-Log ('  curl: ' + $script:CurlVersionLine) 'DarkGray'
        Write-Log ("  контрольный запрос к настоящему Spotify ($RealSpotifyIp): " + $direct.Info) 'DarkGray'
        $winws = @(Get-Process -Name 'winws' -ErrorAction SilentlyContinue)
        if ($winws.Count) { Write-Log '  zapret (winws.exe): запущен' 'DarkGray' } else { Write-Log '  zapret (winws.exe): НЕ запущен' 'DarkGray' }
        $tls = @($results | Where-Object { $_.Error -match '^curl (28|35)' }).Count
        if ($results.Count) { Write-Log ("  адресов с обрывом/зависанием TLS-рукопожатия: $tls из $($results.Count)") 'DarkGray' }
        Write-Log ''
        if (-not $direct.Ok) {
            Write-Log 'Даже прямой HTTPS до Spotify не проходит — проблема на этом ПК, а не в адресах.' 'Red'
            Write-Log 'Проверь интернет, антивирус/фаервол (не блокирует ли curl), не включён ли VPN/прокси.' 'Red'
        } elseif (-not $winws.Count) {
            Write-Log 'Прямой доступ есть, а прокси не отвечают. Похоже, провайдер режет их (DPI).' 'Red'
            Write-Log 'zapret сейчас не запущен — запусти его (service.bat или general.bat) и повтори.' 'Red'
        } else {
            Write-Log 'Прямой доступ есть, а все найденные прокси сейчас мертвы или заблокированы.' 'Red'
            Write-Log 'Попробуй другую стратегию zapret (general ALT...) или впиши свежие IP в candidates.txt.' 'Red'
        }
        if (-not $ProbeOnly) { Write-Log 'hosts НЕ изменён.' 'Red' }
        Exit-Script 2
    }

    if ($ProbeOnly) { Write-Log "Лучший сейчас: $($best[0].Ip)" 'Green'; Exit-Script 0 }

    # ---------- 5. Выбор и запись ----------
    $currentGood = @($results | Where-Object { $_.Full -and ($currentIps -contains $_.Ip) })
    if ($currentGood.Count -and $hasOurBlock -and -not $Force) {
        Write-Log "Текущий адрес $($currentGood[0].Ip) работает — менять ничего не нужно." 'Green'
        Exit-Script 0
    }
    if ($currentGood.Count -and -not $Force) {
        $chosen = @($currentGood | Select-Object -First $IpCount | ForEach-Object { $_.Ip })
        Write-Log 'Адрес жив, но записи старого формата — перепишу полным списком доменов.' 'Yellow'
    } else {
        $chosen = @($best | Select-Object -First $IpCount | ForEach-Object { $_.Ip })
        if (-not $best[0].Full) { Write-Log 'Полностью рабочих адресов нет, беру лучший из частично рабочих.' 'Yellow' }
    }

    [string[]]$cleanLines = Remove-SpotifyEntries $hostsLines
    [string[]]$blockLines = New-SpotifyBlock $chosen
    [string[]]$newLines   = $cleanLines + @('') + $blockLines
    Save-Hosts $newLines
    Clear-Dns

    $check = $null
    try { $check = ([Net.Dns]::GetHostAddresses('api.spotify.com') | Select-Object -First 1).IPAddressToString } catch {}
    if ($check -and ($chosen -contains $check)) {
        Write-Log "Готово: Spotify теперь идёт через $($chosen -join ', ')." 'Green'
    } else {
        Write-Log "hosts записан ($($chosen -join ', ')), но api.spotify.com резолвится в '$check'. Возможно, мешает DNS-over-HTTPS или антивирус." 'Yellow'
    }

    $changed = (@($currentIps) -join ',') -ne ($chosen -join ',')
    if ($RestartSpotify -and $changed -and -not $IsSystem) { Restart-SpotifyApp }
    elseif ($changed -and -not $IsSystem) { Write-Log 'Полностью закрой Spotify (и в трее) и открой снова.' 'Cyan' }

    Exit-Script 0
} catch {
    Write-Log ("Ошибка: " + $_.Exception.Message) 'Red'
    Exit-Script 1
}
