<#
.SYNOPSIS
    Compara las respuestas de la API antigua (ASP) y de la fachada Legacy de FEP.Api para las mismas peticiones
    (fase 2 de docs/migracion-produccion.md: «comparación en sombra»).

.DESCRIPTION
    Para cada línea del fichero de peticiones (operación + parámetros, SIN credenciales) hace la misma petición GET a
    <Antigua>/API/Produccion/... y a <Nueva>/API/Produccion/..., normaliza los dos JSON (mismo formato, mismo orden de
    campos) y los compara. Escribe un informe Markdown con las coincidencias y, para cada diferencia, las dos respuestas.

    - Solo hace peticiones de LECTURA (las operaciones del fichero). No incluyas operaciones que escriben.
    - Pensado para preproducción: -Antigua apuntando a /api/desarrollo o a una copia, -Nueva a api-pre.
    - Las credenciales se leen de las variables de entorno FEP_ORG_ID y FEP_SECRET_KEY (nunca de un fichero ni de un
      parámetro, para que no queden en el historial). La API antigua exige enviarlas en la URL: no compartas el
      informe de la consola de red ni los logs del servidor que las contengan.
    - El informe no incluye las credenciales. Puede contener datos de clubes o personas según las operaciones:
      guárdalo fuera del repositorio.

.PARAMETER Antigua
    URL base de la API antigua, p. ej. https://padelfederacion.es (sin /API/Produccion).

.PARAMETER Nueva
    URL base de FEP.Api, p. ej. https://api-pre.padelfederacion.es.

.PARAMETER Peticiones
    Fichero con una petición por línea: «Operacion?param=valor&…». Líneas vacías y que empiezan por # se ignoran.

.PARAMETER Informe
    Fichero Markdown de salida (por defecto, en la carpeta temporal del usuario).

.EXAMPLE
    $env:FEP_ORG_ID = '...'; $env:FEP_SECRET_KEY = '...'
    powershell -NoProfile -File tools\comparar-api.ps1 -Antigua https://padelfederacion.es -Nueva https://api-pre.padelfederacion.es
#>
param(
    [Parameter(Mandatory)] [string] $Antigua,
    [Parameter(Mandatory)] [string] $Nueva,
    [string] $Peticiones,
    [string] $Informe
)

$ErrorActionPreference = 'Stop'
$carpeta = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Peticiones) { $Peticiones = Join-Path $carpeta 'comparar-api.peticiones.txt' }
if (-not $Informe) { $Informe = Join-Path $env:TEMP ("comparacion-api-{0:yyyyMMdd-HHmm}.md" -f (Get-Date)) }

$org = $env:FEP_ORG_ID
$clave = $env:FEP_SECRET_KEY
if (-not $org -or -not $clave) {
    throw 'Define las variables de entorno FEP_ORG_ID y FEP_SECRET_KEY (credenciales de la API antigua) antes de ejecutar.'
}

$credenciales = 'Org_id=' + [uri]::EscapeDataString($org) + '&Secret_Key=' + [uri]::EscapeDataString($clave)
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Pedir([string] $base, [string] $peticion) {
    $separador = if ($peticion.Contains('?')) { '&' } else { '?' }
    $url = $base.TrimEnd('/') + '/API/Produccion/' + $peticion + $separador + $credenciales
    try {
        $respuesta = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 60
        $estado = [int]$respuesta.StatusCode
        $texto = $utf8.GetString($respuesta.RawContentStream.ToArray())
    }
    catch [System.Net.WebException] {
        $r = $_.Exception.Response
        $estado = if ($r) { [int]$r.StatusCode } else { 0 }
        $texto = if ($r) { (New-Object IO.StreamReader($r.GetResponseStream(), $utf8)).ReadToEnd() } else { $_.Exception.Message }
    }
    [pscustomobject]@{ Estado = $estado; Texto = $texto }
}

function Normalizar([string] $texto) {
    try { ($texto | ConvertFrom-Json) | ConvertTo-Json -Depth 50 -Compress }
    catch { $null }   # JSON no válido (la API antigua a veces lo devuelve roto)
}

$lineas = Get-Content $Peticiones -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') }
$resultados = foreach ($peticion in $lineas) {
    $a = Pedir $Antigua $peticion
    $n = Pedir $Nueva $peticion
    $ja = Normalizar $a.Texto
    $jn = Normalizar $n.Texto
    $veredicto =
        if ($null -eq $ja -and $null -eq $jn) { 'Ninguna devuelve JSON válido' }
        elseif ($null -eq $ja) { 'La antigua no devuelve JSON válido' }
        elseif ($null -eq $jn) { 'La nueva no devuelve JSON válido' }
        elseif ($ja -ceq $jn) { 'Igual' }
        else { 'DISTINTA' }
    Write-Host ("{0,-12} {1}" -f $veredicto.Split(' ')[0], $peticion)
    [pscustomobject]@{ Peticion = $peticion; Veredicto = $veredicto; Antigua = $a; Nueva = $n }
}

$sb = New-Object Text.StringBuilder
[void]$sb.AppendLine('# Comparación API antigua frente a fachada Legacy')
[void]$sb.AppendLine()
[void]$sb.AppendLine("- Fecha: $(Get-Date -Format 'dd/MM/yyyy HH:mm')  ")
[void]$sb.AppendLine("- Antigua: $Antigua  ")
[void]$sb.AppendLine("- Nueva: $Nueva  ")
[void]$sb.AppendLine("- Iguales: $(@($resultados | Where-Object Veredicto -eq 'Igual').Count) de $(@($resultados).Count)")
[void]$sb.AppendLine()
[void]$sb.AppendLine('| Petición | Resultado | HTTP antigua | HTTP nueva |')
[void]$sb.AppendLine('|---|---|---|---|')
foreach ($r in $resultados) {
    [void]$sb.AppendLine("| ``$($r.Peticion)`` | $($r.Veredicto) | $($r.Antigua.Estado) | $($r.Nueva.Estado) |")
}
foreach ($r in $resultados | Where-Object Veredicto -ne 'Igual') {
    [void]$sb.AppendLine()
    [void]$sb.AppendLine("## $($r.Peticion) — $($r.Veredicto)")
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('Antigua:')
    [void]$sb.AppendLine('```json')
    [void]$sb.AppendLine($r.Antigua.Texto)
    [void]$sb.AppendLine('```')
    [void]$sb.AppendLine('Nueva:')
    [void]$sb.AppendLine('```json')
    [void]$sb.AppendLine($r.Nueva.Texto)
    [void]$sb.AppendLine('```')
}
[IO.File]::WriteAllText($Informe, $sb.ToString(), $utf8)

"Informe: $Informe"
if (@($resultados | Where-Object Veredicto -ne 'Igual').Count -gt 0) { exit 1 }
