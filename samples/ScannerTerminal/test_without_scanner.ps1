[CmdletBinding()]
param(
    [int]$Port = 5099,
    [string]$Catalog = ''
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($Catalog)) {
    $Catalog = Join-Path $root 'samples\ScannerPrototype\wms_export.csv'
}

$exe = Join-Path $root 'samples\ScannerTerminal\bin\Debug\net11.0\Compacty.Palletization.ScannerTerminal.exe'
if (-not (Test-Path $exe)) {
    Write-Host "Terminal binary not found. Run: dotnet build Compacty.slnx -c Debug"
    exit 1
}
if (-not (Test-Path $Catalog)) {
    Write-Host "Catalog not found: $Catalog"
    exit 1
}

$base = "http://127.0.0.1:$Port"
$suffix = [Guid]::NewGuid().ToString('N')
$outLog = Join-Path $env:TEMP "compacty_terminal_out_$suffix.log"
$errLog = Join-Path $env:TEMP "compacty_terminal_err_$suffix.log"
$dataDir = Join-Path $env:TEMP "compacty_terminal_data_$suffix"
$proc = Start-Process -FilePath $exe `
    -ArgumentList @('--catalog', $Catalog, '--listen', $base, '--data-dir', $dataDir) `
    -WorkingDirectory $root -PassThru -WindowStyle Hidden `
    -RedirectStandardOutput $outLog -RedirectStandardError $errLog

function Check([bool]$condition, [string]$message) {
    if ($condition) {
        Write-Host "PASS: $message"
    } else {
        throw "FAIL: $message"
    }
}

function Invoke-Api([string]$method, [string]$path, $body = $null) {
    $uri = "$base$path"
    if ($null -eq $body) {
        return Invoke-RestMethod -Method $method -Uri $uri -ContentType 'application/json' -TimeoutSec 15
    }
    $json = $body | ConvertTo-Json -Compress
    return Invoke-RestMethod -Method $method -Uri $uri -ContentType 'application/json' -Body $json -TimeoutSec 15
}

$failed = $false
try {
    $ready = $false
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 250
        try {
            $health = Invoke-RestMethod -Uri "$base/api/health" -TimeoutSec 2
            $ready = $true
            break
        } catch { }
    }
    Check $ready "terminal server is up on $base"
    Check ($health.products -ge 4) "catalog loaded ($($health.products) products)"

    $state = Invoke-Api 'POST' '/api/sessions'
    $sid = $state.id
    Check ([bool]$sid) "session created ($sid)"
    Check ($state.pallets.Count -eq 2) "two pallets configured"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '359032281031600003' }
    Check ($state.palletLabels.Count -eq 1) "pallet SSCC label accepted"
    Check ($state.pallets[0].label -like 'SSCC 359032281031600003*') "pallet-a label is shown"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '15903228103169' }
    Check ($state.status -eq 'Solved' -and $state.placedCount -eq 1 -and $state.totalItemCount -eq 1) "first GTIN-14 case placed (1/1)"
    Check ($state.stepCount -eq 1 -and $state.chunks[0].steps[0].palletId) "picking plan step has pallet"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '(01)18437027051361' }
    Check ($state.status -eq 'Solved' -and $state.placedCount -eq 2 -and $state.totalItemCount -eq 2) "GS1 GTIN-14 case placed (2/2)"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '15903228103169' }
    Check ($state.placedCount -eq 3 -and $state.totalItemCount -eq 3 -and $state.stepCount -eq 3) "repeated scan created third instance (3/3)"

    $unitStatus = 0
    try {
        Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '5903228103162' } | Out-Null
        $unitStatus = 200
    } catch {
        $unitStatus = [int]$_.Exception.Response.StatusCode
    }
    Check ($unitStatus -eq 400) "retail unit EAN rejected with HTTP 400"
    $state = Invoke-Api 'GET' "/api/sessions/$sid"
    Check ($state.items.Count -eq 3) "rejected unit scan did not modify the session"

    $steps = @($state.chunks | ForEach-Object { $_.steps } | ForEach-Object { $_ })
    Check ($steps.Count -eq 3) "plan has three steps"
    foreach ($step in $steps) {
        $state = Invoke-Api 'POST' "/api/sessions/$sid/confirm" @{ itemId = $step.itemId; confirmed = $true }
    }
    Check ($state.confirmedCount -eq 3 -and $state.stepCount -eq 3) "all three steps confirmed"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/finish"
    Check ($state.finished -eq $true) "session finished"
    Check ($state.validation.status -eq 'Solved' -and $state.validation.hardConstraintsValid -eq $true) "layout validation passed (Solved, hard constraints valid)"
    Check ($state.validation.violations.Count -eq 0) "layout validation has zero violations"
    Check ($state.validation.placedCount -eq 3 -and $state.validation.totalItemCount -eq 3) "validation placed 3/3"

    $state = Invoke-Api 'POST' "/api/sessions/$sid/reset"
    Check ($state.items.Count -eq 0 -and $null -eq $state.status) "reset cleared the session"
    $state = Invoke-Api 'POST' "/api/sessions/$sid/scan" @{ code = '15903228103169' }
    $state = Invoke-Api 'POST' "/api/sessions/$sid/undo"
    Check ($state.items.Count -eq 0 -and $null -eq $state.status) "undo removed the last scan"

    Write-Host 'ALL_OK'
} catch {
    Write-Host $_.Exception.Message
    $failed = $true
} finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 200
    if ($failed) {
        $outText = Get-Content $outLog -Raw -ErrorAction SilentlyContinue
        $errText = Get-Content $errLog -Raw -ErrorAction SilentlyContinue
        if ($outText) { Write-Host '--- server stdout ---'; Write-Host $outText }
        if ($errText) { Write-Host '--- server stderr ---'; Write-Host $errText }
    }
    Remove-Item $outLog, $errLog -Force -ErrorAction SilentlyContinue
    Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failed) { exit 1 } else { exit 0 }
