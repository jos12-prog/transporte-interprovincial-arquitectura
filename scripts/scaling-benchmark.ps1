$ErrorActionPreference = 'Stop'

$baseUrl = if ($env:API_BASE_URL) { $env:API_BASE_URL.TrimEnd('/') } else { 'http://localhost:8080' }
$resultsDirectory = Join-Path (Get-Location) 'tests/performance/results'
[System.IO.Directory]::CreateDirectory($resultsDirectory) | Out-Null
$summaries = @()
$apiCpus = if ($env:BENCHMARK_API_CPUS) { $env:BENCHMARK_API_CPUS } else { '1' }
$env:BENCHMARK_API_CPUS = $apiCpus
$composeFiles = @('-f', 'docker-compose.yml', '-f', 'deploy/benchmark/api-cpu-limit.yml')

foreach ($replicaCount in @(1, 3)) {
    Write-Host "Starting Compose with $replicaCount API replica(s), $apiCpus CPU each..."
    docker compose @composeFiles up --build -d --scale "api=$replicaCount"
    if ($LASTEXITCODE -ne 0) { throw "docker compose up failed for $replicaCount replica(s)." }

    $healthy = $false
    for ($attempt = 1; $attempt -le 60; $attempt++) {
        try {
            $health = Invoke-RestMethod -Uri "$baseUrl/health" -TimeoutSec 3
            if ($health.status -eq 'healthy') { $healthy = $true; break }
        }
        catch { Start-Sleep -Seconds 2 }
        if (-not $healthy) { Start-Sleep -Seconds 2 }
    }
    if (-not $healthy) {
        docker compose ps
        throw "API gateway did not become healthy with $replicaCount replica(s)."
    }

    $summaryPath = Join-Path $resultsDirectory "replicas-$replicaCount.json"
    # El hostname de cada contenedor (X-Instance) son los 12 primeros caracteres de su ID.
    $env:INSTANCES = (@(docker compose ps -q api) | ForEach-Object { $_.Substring(0, 12) }) -join ','
    $env:SUMMARY_PATH = $summaryPath
    k6 run tests/performance/replicas-search.js
    # 99 = algún threshold no se cumplió; el resultado igual se registra para comparar 1 vs 3 réplicas.
    if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 99) { throw "k6 failed for $replicaCount replica(s); see its complete output above." }
    if ($LASTEXITCODE -eq 99) { Write-Warning "k6 thresholds were not met with $replicaCount replica(s)." }

    $summary = Get-Content $summaryPath -Raw | ConvertFrom-Json
    $distribution = @($summary.metrics.PSObject.Properties | Where-Object { $_.Name -like 'search_requests_by_instance{instance:*' } | ForEach-Object {
        $instanceName = [regex]::Match($_.Name, 'instance:([^,}]+)').Groups[1].Value
        [pscustomobject]@{ Instance = $instanceName; Requests = $_.Value.values.count }
    })
    $summaries += [pscustomobject]@{
        Replicas = $replicaCount
        CpusPerReplica = $apiCpus
        RequestsPerSecond = [math]::Round($summary.metrics.http_reqs.values.rate, 2)
        P95Milliseconds = [math]::Round($summary.metrics.http_req_duration.values.'p(95)', 2)
        HttpFailuresPercent = [math]::Round($summary.metrics.http_req_failed.values.rate * 100, 3)
        RequestsByInstance = ($distribution | ForEach-Object { "$($_.Instance)=$($_.Requests)" }) -join ', '
        Summary = $summaryPath
    }
}

Remove-Item Env:INSTANCES, Env:SUMMARY_PATH, Env:BENCHMARK_API_CPUS -ErrorAction SilentlyContinue
$summaries | Format-Table -AutoSize

Write-Host 'Restoring the normal stack (three replicas without CPU limit)...'
docker compose up -d
Write-Host 'The Compose stack remains running with three API replicas. No volumes were removed.'
