<#
.SYNOPSIS
    Shows which IP blacklists RepuTrac checks, compared with two public checkers, and the live answer for an IP address.

.DESCRIPTION
    1. Coverage: every list of the two checkers is "Checked", "Covered" (the same data through another list) or
       "Left out" with the reason. "MISSING" means nobody has looked at that list yet.
    2. Live test: asks every list RepuTrac uses (read from Blocklists.cs, so it is always the current code) about the
       address through Google's DNS, the same way the scanner does.
    Reads only; no key is needed. Spamhaus needs the DQS key and is therefore not asked here.

.EXAMPLE
    .\scripts\check-blocklists.ps1 -Ip 172.253.116.14
    .\scripts\check-blocklists.ps1                        # coverage only
#>
[CmdletBinding()]
param(
    [string] $Ip
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# The lists in the code: List("Name", "zone", ...) and LowTrust("Name", "zone", ...).
$source = Join-Path $PSScriptRoot '..\backend\src\SolvoSky.Easm.Infrastructure\Modules\RepuTrac\IpReputation\Blocklists.cs'
$code = Get-Content -Raw -Path $source
$used = [ordered]@{}
foreach ($match in [regex]::Matches($code, '(List|LowTrust)\("([^"]+)", "([^"]+)", "')) {
    $used[$match.Groups[3].Value] = [pscustomobject]@{ Name = $match.Groups[2].Value; LowTrust = $match.Groups[1].Value -eq 'LowTrust' }
}

# Lists of the two public checkers, as shown on 2026-12-10.
$checkers = [ordered]@{
    'First tool (52 lists)' = 'all.s5h.net b.barracudacentral.org bl.spamcop.net blacklist.woody.ch bogons.cymru.com cbl.abuseat.org cdl.anti-spam.org.cn db.wpbl.info dnsbl-1.uceprotect.net dnsbl-2.uceprotect.net dnsbl-3.uceprotect.net dnsbl.anticaptcha.net dnsbl.dronebl.org dnsbl.inps.de dnsbl.sorbs.net dnsbl.spfbl.net duinv.aupads.org dul.dnsbl.sorbs.net dyna.spamrats.com dynip.rothen.com http.dnsbl.sorbs.net ips.backscatterer.org ix.dnsbl.manitu.net korea.services.net misc.dnsbl.sorbs.net noptr.spamrats.com orvedb.aupads.org pbl.spamhaus.org proxy.bl.gweep.ca psbl.surriel.com relays.bl.gweep.ca relays.nether.net sbl.spamhaus.org short.rbl.jp singular.ttk.pte.hu smtp.dnsbl.sorbs.net socks.dnsbl.sorbs.net spam.dnsbl.anonmails.de spam.dnsbl.sorbs.net spam.spamrats.com spambot.bls.digibase.ca spamrbl.imp.ch spamsources.fabel.dk ubl.lashback.com ubl.unsubscore.com virus.rbl.jp web.dnsbl.sorbs.net wormrbl.imp.ch xbl.spamhaus.org z.mailspike.net zen.spamhaus.org zombie.dnsbl.sorbs.net'
    'HetrixTools (68 IPv4 lists)' = 'z.mailspike.net 0spam.fusionzero.com all.s5h.net all.spamrats.com b.barracudacentral.org backscatter.spameatingmonkey.net bb.barracudacentral.org bl.drmx.org bl.mailspike.net bl.nosolicitado.org bl.rbl.polspam.pl bl.rbl.scrolloutf1.com bl.scientificspam.net bl.spamcop.net bl.spameatingmonkey.net bl.suomispam.net bl.worst.nosolicitado.org black.junkemailfilter.com black.mail.abusix.zone cart00ney.surriel.com cbl.abuseat.org dnsbl-1.uceprotect.net dnsbl-2.uceprotect.net dnsbl-3.uceprotect.net dnsbl.dronebl.org dnsbl.justspam.org dnsbl.kempt.net dnsbl.net.ua dnsbl.spfbl.net dnsbl.tornevall.org dnsbl.zapbl.net dnsrbl.swinog.ch dyna.spamrats.com exploit.mail.abusix.zone fnrbl.fast.net hostkarma.junkemailfilter.com invaluement-SIP invaluement-SIP/24 ips.backscatterer.org mail-abuse.blacklist.jippg.org mail-abuse.com Microsoft-SNDS-Blocklist Microsoft-SNDS-Red Microsoft-SNDS-Yellow multi.surbl.org netscan.rbl.blockedservers.com noptr.spamrats.com bl.nordspam.com pbl.spamhaus.org psbl.surriel.com rbl.abuse.ro rbl.blockedservers.com rbl.dns-servicios.com rbl.interserver.net rbl2.triumf.ca rep.mailspike.net sbl.spamhaus.org spam.dnsbl.anonmails.de spam.pedantic.org spam.rbl.blockedservers.com spam.spamrats.com spamrbl.imp.ch spamsources.fabel.dk talosintelligence.com torexit.dan.me.uk truncate.gbudb.net xbl.spamhaus.org zen.spamhaus.org'
}

$covered = @{
    'zen.spamhaus.org' = 'Spamhaus ZEN (needs your Spamhaus key)'; 'sbl.spamhaus.org' = 'Spamhaus ZEN (needs your Spamhaus key)'
    'xbl.spamhaus.org' = 'Spamhaus ZEN (needs your Spamhaus key)'; 'pbl.spamhaus.org' = 'Spamhaus ZEN (needs your Spamhaus key)'
    'cbl.abuseat.org' = 'Spamhaus ZEN (needs your Spamhaus key)'
    'z.mailspike.net' = 'bl.mailspike.net'; 'rep.mailspike.net' = 'bl.mailspike.net'
    'bb.barracudacentral.org' = 'b.barracudacentral.org'; 'bl.worst.nosolicitado.org' = 'bl.nosolicitado.org (same operator)'
    'hostkarma.junkemailfilter.com' = 'black.junkemailfilter.com'
    'netscan.rbl.blockedservers.com' = 'rbl.blockedservers.com'; 'spam.rbl.blockedservers.com' = 'rbl.blockedservers.com'
    'multi.surbl.org' = 'Domain Reputation (it lists domains)'
}

function Get-LeftOutReason([string] $zone) {
    switch -Regex ($zone) {
        'sorbs\.net$' { return 'closed since June 2024' }
        'spamrats\.com$' { return 'needs a SpamRATS key and own DNS servers' }
        'abusix\.zone$' { return 'needs an Abusix key' }
        '^invaluement|^mail-abuse\.com$' { return 'paid service' }
        '^Microsoft-SNDS' { return 'only for the registered owner of the address' }
        '^talosintelligence' { return 'web site only, no lookup service' }
        '^bogons\.cymru' { return 'unused address space only; never a public address' }
        '^cart00ney' { return 'closed' }
        '^bl\.rbl\.polspam|^rbl\.dns-servicios' { return 'cannot be tested for being alive; polspam lists 8.8.8.8' }
        '^fnrbl\.fast' { return 'no published meaning; lists home connections' }
        '^(blacklist\.woody|cdl\.anti-spam|db\.wpbl|dnsbl\.anticaptcha|dnsbl\.inps|duinv\.|orvedb\.|dynip\.|ix\.dnsbl|proxy\.bl|relays\.|short\.rbl|virus\.rbl|ubl\.|wormrbl|dnsbl\.kempt|dnsbl\.net\.ua|rbl2\.triumf|bl\.rbl\.scrolloutf1)' { return 'no longer gives usable answers' }
    }

    return $null
}

foreach ($checker in $checkers.Keys) {
    $rows = foreach ($zone in $checkers[$checker].Split(' ')) {
        if ($used.Contains($zone)) { [pscustomobject]@{ List = $zone; Status = 'Checked'; Detail = $used[$zone].Name } }
        elseif ($covered.ContainsKey($zone)) { [pscustomobject]@{ List = $zone; Status = 'Covered'; Detail = $covered[$zone] } }
        else {
            $reason = Get-LeftOutReason $zone
            if ($reason) { [pscustomobject]@{ List = $zone; Status = 'Left out'; Detail = $reason } }
            else { [pscustomobject]@{ List = $zone; Status = 'MISSING'; Detail = 'not looked at yet' } }
        }
    }

    Write-Host ''
    Write-Host "== $checker" -ForegroundColor Cyan
    $rows | Sort-Object Status, List | Format-Table -AutoSize | Out-Host
    ($rows | Group-Object Status | ForEach-Object { '{0}: {1}' -f $_.Name, $_.Count }) -join '   ' | Write-Host -ForegroundColor Yellow
}

if (-not $Ip) { return }

$address = $null
if (-not [Net.IPAddress]::TryParse($Ip, [ref] $address) -or $address.AddressFamily -ne 'InterNetwork' -or $address.ToString() -ne $Ip) {
    throw 'Give one IPv4 address, for example -Ip 172.253.116.14 (the blacklists have no IPv6 data).'
}

$parts = $Ip.Split('.')
[array]::Reverse($parts)
$reversed = $parts -join '.'

function Get-Answer([string] $name) {
    try {
        $reply = Invoke-RestMethod -Uri "https://dns.google/resolve?name=$name&type=A" -TimeoutSec 10
    }
    catch { return 'No answer' }
    if ($reply.Status -eq 3) { return 'Not listed' }
    if ($reply.Status -ne 0) { return 'No answer' }
    $codes = @($reply.Answer | Where-Object { $_.type -eq 1 } | ForEach-Object { $_.data })
    if ($codes.Count -eq 0) { return 'Not listed' }
    return 'LISTED ' + ($codes -join ', ')
}

Write-Host ''
Write-Host "== Live answers for $Ip" -ForegroundColor Cyan
$live = foreach ($zone in $used.Keys) {
    [pscustomobject]@{ List = $used[$zone].Name; Zone = $zone; Answer = Get-Answer "$reversed.$zone" }
}

$live | Sort-Object { $_.Answer -notlike 'LISTED*' }, List | Format-Table -AutoSize | Out-Host
$listed = @($live | Where-Object { $_.Answer -like 'LISTED*' }).Count
Write-Host "$listed of $($used.Count) lists contain $Ip. Network-wide and low-trust lists show as low-impact in RepuTrac." -ForegroundColor Yellow
