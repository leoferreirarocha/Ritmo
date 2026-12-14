[CmdletBinding()]
param([string]$Bin, [switch]$Scheduler)
if (!$Bin) { $Bin = "$PSScriptRoot\..\bin\Release\net48" }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Bin = (Resolve-Path -LiteralPath $Bin).Path
$env:PATH = $Bin + ';' + $env:PATH
[void][Reflection.Assembly]::LoadFrom("$Bin\LibGit2Sharp.dll")
[void][Reflection.Assembly]::LoadFrom("$Bin\Ritmo.exe")
function Confirm-Test($ok,[string]$label) {
    if (!$ok) { throw "FAIL $label" }
    Write-Output "OK $label"
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('Ritmo-Tests-' + [Guid]::NewGuid().ToString('N'))
$dir = Join-Path $root 'Project with spaces'
[void][IO.Directory]::CreateDirectory($dir)
function Invoke-TestGit([string[]]$arguments) {
    $result = & git.exe -C $dir -c user.name=RitmoTest -c user.email=tests@example.invalid @arguments
    if ($LASTEXITCODE) { throw "git $arguments" }
    return $result
}
try {
    $project = [Ritmo.Engine]::Create($dir)
    Confirm-Test ($project.clean -and $project.branch -eq 'main') 'new repository on main'
    $plan = New-Object Ritmo.Plan
    $plan.path = $dir
    $plan.branch = $project.branch
    $plan.email = 'tests@example.invalid'
    $plan.name = 'RitmoTest'
    Add-Type -AssemblyName System.Web.Extensions
    $serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
    $plan = $serializer.Deserialize([Ritmo.Data]::Json($plan),[Ritmo.Plan])
    $legacy = $serializer.Deserialize('{"counts":{"c":2,"java":3,"python":3}}',[Ritmo.Plan])
    $legacy.NormalizeMix()
    Confirm-Test ($legacy.weights['java'] -eq 3 -and $legacy.weights['c'] -eq 2 -and $legacy.order[0] -eq 'python') 'version 1.1 migration'
    $legacy.order=@('java','c','python')
    $legacy.fixedTotal=1
    $fixed=[Ritmo.DailyPlan]::Counts($legacy,'2026-12-14')
    Confirm-Test ($fixed['java'] -eq 1 -and $fixed['python'] -eq 0 -and $fixed.Count -eq 3) 'equal weights, smaller total, higher row first'
    $legacy.minimum=12
    $legacy.maximum=12
    $legacy.randomCount=$true
    $draw=[Ritmo.DailyPlan]::Counts($legacy,'2026-12-14')
    Confirm-Test ($draw['java'] -eq 5 -and $draw['c'] -eq 3 -and $draw['python'] -eq 4) 'fractional ties in random mode'
    $legacy.weights['python']=999
    $legacy.weights['c']=1
    foreach ($goal in 1,2,3,4,8,999,1002,2000,2996,2997) {
        $dist=[Ritmo.DailyPlan]::Split($legacy,$goal,$true)
        $stats=$dist.Values | Measure-Object -Sum -Minimum -Maximum
        if ($stats.Sum -ne $goal -or $stats.Maximum -gt 999 -or ($goal -ge 3 -and $stats.Minimum -lt 1)) {throw 'Invalid allocation'}
    }
    Confirm-Test ($legacy.weights['python'] -eq 999) 'fixed allocation limits and weight stability'
    $r = [Ritmo.Engine]::Run($plan,$true,$false,$null)
    Confirm-Test ($r.pending -eq 25 -and !$r.error -and !(Test-Path "$dir\.ritmo")) "preview 25, no writes $($r.error)"
    $r = [Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.created -eq 25 -and !$r.error) "25 generated $($r.error)"
    $r = [Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.existing -eq 25 -and !$r.created -and !$r.error) "idempotent $($r.error)"
    foreach ($item in [Ritmo.Data]::Languages) { $plan.counts[$item.id] = 6 }
    $r = [Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.existing -eq 25 -and $r.created -eq 95 -and !$r.error) "20 languages and changed quantities $($r.error)"
    Confirm-Test ((Invoke-TestGit @('rev-list','--count','HEAD')) -eq '120') '120 commits'
    Confirm-Test (!(Invoke-TestGit @('status','--porcelain'))) 'Git agrees on clean state'
    $files = @(Invoke-TestGit @('ls-files'))
    Confirm-Test ($files.Count -eq 20 -and @($files | Where-Object { !$_.StartsWith('.ritmo/') }).Count -eq 0) 'isolated files'
    $repo = [LibGit2Sharp.Repository]::new($dir)
    try {
        [Ritmo.Publisher]::CheckRange($repo,$repo.Head.Tip,'')
        $tip = $repo.Head.Tip.Sha
    } finally {$repo.Dispose()}
    Confirm-Test $true 'one valid example per commit, including Scratch'
    $bare = Join-Path $root 'test.git'
    Invoke-TestGit @('init','-q','--bare',$bare)
    Invoke-TestGit @('remote','add','origin',$bare)
    $repo = [LibGit2Sharp.Repository]::new($dir)
    try {
        $transfer = [Ritmo.Publisher].GetMethod('Transfer',[Reflection.BindingFlags]'NonPublic, Static')
        $transfer.Invoke($null,@($repo,$plan))
        $transfer.Invoke($null,@($repo,$plan))
        $remoteTip = Invoke-TestGit @('--git-dir',$bare,'rev-parse','refs/heads/main')
        Confirm-Test ($tip -eq $remoteTip) 'normal push and retry to a local bare repository'
    } finally {$repo.Dispose()}
    Invoke-TestGit @('remote','remove','origin')
    $lock = [IO.File]::Open("$dir\.git\daily-code.lock",'OpenOrCreate','ReadWrite','None')
    try {
        $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
        Confirm-Test ($r.error -and !$r.created) 'concurrent execution blocked'
    } finally { $lock.Dispose() }
    $plan.randomCount=$true
    $plan.minimum=121
    $plan.maximum=121
    $r=[Ritmo.Engine]::Run($plan,$true,$false,$null)
    Confirm-Test ($r.pending -eq 1 -and $r.existing -eq 120 -and $r.target -eq 121) 'daily total includes earlier commits'
    $plan.minimum=10
    $plan.maximum=100
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.created -eq 0 -and $r.existing -eq 120 -and !$r.error) 'lower random target creates no extra commits'
    $plan.randomCount=$false
    $rollDir = Join-Path $root 'random draw'
    [void][IO.Directory]::CreateDirectory($rollDir)
    [void][Ritmo.Engine]::Create($rollDir)
    $roll = $serializer.Deserialize([Ritmo.Data]::Json($plan),[Ritmo.Plan])
    $roll.path=$rollDir
    $roll.randomCount=$true
    $roll.minimum=8
    $roll.maximum=15
    $preview=[Ritmo.Engine]::Run($roll,$true,$false,$null)
    $first=[Ritmo.Engine]::Run($roll,$false,$true,$null)
    $retry=[Ritmo.Engine]::Run($roll,$false,$false,$null)
    Confirm-Test (!$first.error -and !$retry.error -and $preview.pending -eq $first.created -and $first.created -ge 8 -and $first.created -le 15 -and !$retry.created -and $retry.existing -eq $first.created) 'random total, manual preview and scheduled retry agree'
    $roll.randomCount=$false
    $roll.fixedTotal=$first.created
    $roll.order=@($roll.Selected())
    [Array]::Reverse($roll.order)
    $again=[Ritmo.Engine]::Run($roll,$false,$false,$null)
    Confirm-Test (!$again.error -and !$again.created -and $again.existing -eq $first.created) 'no extra commits after reordering or changing modes'
    $plan.branch='other'
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.error -and !$r.created) 'wrong branch'
    $plan.branch='main'
    $plan.counts['python']=7
    Set-Content -LiteralPath "$dir\manual.txt" -Value 'user'
    Invoke-TestGit @('add','manual.txt')
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.error -and !$r.created -and (Invoke-TestGit @('diff','--cached','--name-only')) -eq 'manual.txt') 'staged work preserved'
    Invoke-TestGit @('commit','-q','-m','manual')
    $bad=$false
    $repo = [LibGit2Sharp.Repository]::new($dir)
    try {[Ritmo.Publisher]::CheckRange($repo,$repo.Head.Tip,'')} catch {$bad=$true} finally {$repo.Dispose()}
    Confirm-Test $bad 'manual commit blocked for push'
    $plan.push=$true
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.created -eq 1 -and $r.sync -eq "pending" -and $r.error) "missing remote keeps commits offline"
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.created -eq 0 -and $r.existing -eq 121 -and $r.sync -eq 'pending') 'retry without duplicates'
    $plan.push=$false
    Add-Content -LiteralPath "$dir\.ritmo\python\example.py" -Value '# manual change'
    Invoke-TestGit @('commit','-q','-a','-m','manual change')
    $plan.counts['python']=8
    $r=[Ritmo.Engine]::Run($plan,$false,$false,$null)
    Confirm-Test ($r.error -and !$r.created -and (Get-Content -LiteralPath "$dir\.ritmo\python\example.py" -Tail 1) -eq '# manual change') 'custom source preserved'
    if ($Scheduler) {
        $testName = 'Ritmo-Test-' + [Guid]::NewGuid().ToString('N')
        $plan.time = (Get-Date).AddHours(2).ToString('HH:mm')
        $plan.daily = $true
        try {
            [Ritmo.Schedule]::Set($plan,$testName,"$Bin\Ritmo.exe")
            $svc = New-Object -ComObject Schedule.Service
            $svc.Connect()
            $job = $svc.GetFolder('\').GetTask($testName)
            Confirm-Test ($job.Definition.Actions.Item(1).Arguments -eq '--daily' -and $job.Definition.Triggers.Item(1).StartBoundary.Contains($plan.time)) 'scheduled task'
            $plan.randomTime=$true
            $plan.start='08:00'
            $plan.end='18:00'
            [Ritmo.Schedule]::Set($plan,$testName,"$Bin\Ritmo.exe")
            $trigger=$svc.GetFolder('\').GetTask($testName).Definition.Triggers.Item(1)
            Confirm-Test ($trigger.StartBoundary.Contains('08:00') -and [Xml.XmlConvert]::ToTimeSpan($trigger.RandomDelay).TotalMinutes -eq 600) 'random Windows window 08:00 to 18:00'
        }
        finally { $plan.daily = $false; [Ritmo.Schedule]::Set($plan,$testName,"$Bin\Ritmo.exe") }
        Confirm-Test $true 'scheduled task removed'
    }
}
finally {
    $actual = (Resolve-Path -LiteralPath $root).Path
    $parent = [IO.Path]::GetTempPath().TrimEnd('\')
    if ((Split-Path -Parent $actual) -eq $parent -and (Split-Path -Leaf $actual) -match '^Ritmo-Tests-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
