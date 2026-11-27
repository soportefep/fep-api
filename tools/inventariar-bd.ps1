<#
.SYNOPSIS
    Catálogo de las tablas y columnas de la BD FEP que usa la web actual en ASP clásico, extraído del SQL de sus páginas.

.DESCRIPTION
    Recorre en SOLO LECTURA los .asp e .inc de la copia de la web actual, junta los literales de texto de VBScript
    (donde está el SQL) y busca sentencias SELECT / INSERT / UPDATE / DELETE para saber:
      - qué tablas se leen y cuáles se escriben, y desde qué zona (pública, gestión, API antigua, include);
      - qué columnas de cada tabla aparecen (en INSERT, UPDATE SET y listas de SELECT).
    No abre los ficheros de conexión (include\conexion*.inc), no se conecta a ninguna base de datos y no guarda
    valores: solo nombres de tablas y columnas. Es una aproximación (el SQL está concatenado en VBScript): sirve para
    saber qué pedir y qué revisar, no sustituye al esquema real.

.PARAMETER Origen
    Carpeta raíz de la web antigua, p. ej. C:\Users\angela\Desktop\mock-web\TICS\WEB.

.PARAMETER EndpointsMd
    Opcional: docs/api/endpoints.md de web-fep-002, para marcar las tablas que ya usan los endpoints migrados.

.PARAMETER Salida
    Carpeta donde se escriben catalogo-tablas.csv y catalogo-tablas.md (por defecto, docs/bd del repositorio).

.EXAMPLE
    powershell -NoProfile -File tools\inventariar-bd.ps1 -Origen C:\Users\angela\Desktop\mock-web\TICS\WEB `
        -EndpointsMd C:\Users\angela\Desktop\dev\web-fep-002\docs\api\endpoints.md
#>
param(
    [Parameter(Mandatory)] [string] $Origen,
    [string] $EndpointsMd,
    [string] $Salida
)

$ErrorActionPreference = 'Stop'
if (-not $Salida) { $Salida = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\docs\bd' }
$Origen = (Resolve-Path $Origen).Path
New-Item -ItemType Directory -Force $Salida | Out-Null

# ── Lectura con detección de codificación (UTF-8 estricto o Windows-1252) ─────────────────────────────
$utf8Estricto = New-Object System.Text.UTF8Encoding($false, $true)
$ansi = [Text.Encoding]::GetEncoding(1252)
function Leer([string] $ruta) {
    $bytes = [IO.File]::ReadAllBytes($ruta)
    try { $utf8Estricto.GetString($bytes) } catch { $ansi.GetString($bytes) }
}

function Zona([string] $relativa) {
    switch -Regex ($relativa) {
        '^gestion\\' { 'gestion'; break }
        '^API\\'     { 'api'; break }
        '^include\\' { 'include'; break }
        '^refs\\'    { 'refs'; break }
        default      { 'publica' }
    }
}

# Nombre de tabla: opcionalmente [dbo]. y corchetes.
$id = '(?:\[?dbo\]?\.)?\[?([A-Za-z_][A-Za-z0-9_]*)\]?'
$opciones = [Text.RegularExpressions.RegexOptions]'IgnoreCase, Singleline'
$reLiteral = [regex]'"((?:[^"\r\n]|"")*)"'
$reLectura = [regex]::new("\b(?:FROM|JOIN)\s+$id", $opciones)
$reInsert  = [regex]::new("\bINSERT\s+INTO\s+$id\s*(?:\(([^)]*)\))?", $opciones)
$reUpdate  = [regex]::new("\bUPDATE\s+$id\s+SET\s+(.{0,1500}?)(?:\bWHERE\b|\bFROM\b|$)", $opciones)
$reDelete  = [regex]::new("\bDELETE\s+(?:FROM\s+)?$id", $opciones)
$reSelect  = [regex]::new('\bSELECT\s+(?:TOP\s*\(?\s*\d+\s*\)?\s+|DISTINCT\s+)*(.{1,1500}?)\s+FROM\s+(.{0,600})', $opciones)
$reTablaAlias = [regex]::new("\b(?:FROM|JOIN)\s+$id(?:\s+(?:AS\s+)?([A-Za-z_][A-Za-z0-9_]*))?", $opciones)
$reAsignacion = [regex]'\[?([A-Za-z_][A-Za-z0-9_]*)\]?\s*='
$reColumna = [regex]'^\s*(?:\[?([A-Za-z_][A-Za-z0-9_]*)\]?\s*\.\s*)?\[?([A-Za-z_][A-Za-z0-9_]*)\]?\s*(?:(?:AS\s+)?\[?[A-Za-z_][A-Za-z0-9_]*\]?)?\s*$'

$noTablas = @('SELECT','WHERE','AND','OR','ON','AS','SET','VALUES','INTO','THE','INFORMATION_SCHEMA','sys','sysobjects')
$palabrasSql = @('SELECT','FROM','WHERE','AND','OR','NOT','NULL','AS','ON','IN','IS','LIKE','BETWEEN','CASE','WHEN','THEN',
                 'ELSE','END','TOP','DISTINCT','ORDER','BY','GROUP','HAVING','JOIN','LEFT','RIGHT','INNER','OUTER','UNION','ALL',
                 'SET','VALUES','INTO','DESC','ASC','EXISTS','COUNT','SUM','MAX','MIN','AVG','CONVERT','CAST','ISNULL','GETDATE')

$tablas = @{}   # nombre -> objeto
function Tabla([string] $nombre) {
    $clave = $nombre.ToUpperInvariant()
    if (-not $tablas.ContainsKey($clave)) {
        $tablas[$clave] = [pscustomobject]@{
            Nombre = $nombre; Lee = @{}; Escribe = @{}; Columnas = @{}; Operaciones = @{}
        }
    }
    $tablas[$clave]
}
function AnotarColumna($tabla, [string] $columna) {
    # Ficheros con codificación mezclada: «AÃ±o» es «Año» en UTF-8 leído como Windows-1252.
    if ($columna -match 'Ã') { $columna = [Text.Encoding]::UTF8.GetString($ansi.GetBytes($columna)) }
    if (-not $columna -or $columna -match '^\d' -or $palabrasSql -contains $columna.ToUpperInvariant()) { return }
    $c = $tabla.Columnas[$columna]; $tabla.Columnas[$columna] = 1 + [int]$c
}

$ficheros = Get-ChildItem $Origen -Recurse -File -Include *.asp, *.inc |
    Where-Object { $_.FullName -notmatch '\\include\\conexion[^\\]*\.inc$' -and $_.FullName -notmatch '\\(js|css)\\' }

$n = 0
foreach ($f in $ficheros) {
    $n++
    $relativa = $f.FullName.Substring($Origen.Length).TrimStart('\')
    $zona = Zona $relativa

    # Quitar líneas de comentario de VBScript y juntar los literales de texto (donde está el SQL).
    $codigo = (Leer $f.FullName) -split "`r?`n" | Where-Object { $_ -notmatch "^\s*('|REM\s)" }
    $sql = ($reLiteral.Matches(($codigo -join "`n")) | ForEach-Object { $_.Groups[1].Value -replace '""', '"' }) -join ' '
    if ($sql -notmatch '(?i)\b(SELECT|INSERT|UPDATE|DELETE)\b') { continue }

    foreach ($m in $reLectura.Matches($sql)) {
        $t = $m.Groups[1].Value; if ($noTablas -contains $t) { continue }
        $o = Tabla $t; $o.Lee["$zona|$relativa"] = 1; $o.Operaciones['SELECT'] = 1
    }
    foreach ($m in $reInsert.Matches($sql)) {
        $o = Tabla $m.Groups[1].Value; $o.Escribe["$zona|$relativa"] = 1; $o.Operaciones['INSERT'] = 1
        if ($m.Groups[2].Success) { $m.Groups[2].Value -split ',' | ForEach-Object { AnotarColumna $o ($_.Trim(' []')) } }
    }
    foreach ($m in $reUpdate.Matches($sql)) {
        $o = Tabla $m.Groups[1].Value; $o.Escribe["$zona|$relativa"] = 1; $o.Operaciones['UPDATE'] = 1
        foreach ($a in $reAsignacion.Matches($m.Groups[2].Value)) { AnotarColumna $o $a.Groups[1].Value }
    }
    foreach ($m in $reDelete.Matches($sql)) {
        $t = $m.Groups[1].Value; if ($noTablas -contains $t) { continue }
        $o = Tabla $t; $o.Escribe["$zona|$relativa"] = 1; $o.Operaciones['DELETE'] = 1
    }
    foreach ($m in $reSelect.Matches($sql)) {
        # Tablas y alias de la sentencia (FROM/JOIN de los 600 caracteres siguientes).
        $alias = @{}
        foreach ($ta in $reTablaAlias.Matches('FROM ' + $m.Groups[2].Value)) {
            $t = $ta.Groups[1].Value; if ($noTablas -contains $t) { continue }
            $alias[$t.ToUpperInvariant()] = $t
            if ($ta.Groups[2].Success -and $palabrasSql -notcontains $ta.Groups[2].Value.ToUpperInvariant()) {
                $alias[$ta.Groups[2].Value.ToUpperInvariant()] = $t
            }
        }
        $distintas = @($alias.Values | Sort-Object -Unique)
        # Lista de columnas: separar por comas que no estén entre paréntesis.
        $lista = $m.Groups[1].Value; $nivel = 0; $actual = ''; $partes = @()
        foreach ($ch in $lista.ToCharArray()) {
            if ($ch -eq '(') { $nivel++ } elseif ($ch -eq ')') { $nivel-- }
            if ($ch -eq ',' -and $nivel -eq 0) { $partes += $actual; $actual = '' } else { $actual += $ch }
        }
        $partes += $actual
        foreach ($p in $partes) {
            $c = $reColumna.Match($p); if (-not $c.Success -or $p -match '\*') { continue }
            $prefijo = $c.Groups[1].Value
            if ($prefijo) { $t = $alias[$prefijo.ToUpperInvariant()] } elseif ($distintas.Count -eq 1) { $t = $distintas[0] } else { $t = $null }
            if ($t) { AnotarColumna (Tabla $t) $c.Groups[2].Value }
        }
    }
}

# ── Tablas que usan los endpoints ya migrados (web-fep-002) ────────────────────────────────────────────
$migradas = @{}
if ($EndpointsMd -and (Test-Path $EndpointsMd)) {
    ([regex]'\b(SFEP_[A-Za-z0-9_]+|[A-Za-z]+UltimoAno)\b').Matches((Get-Content $EndpointsMd -Raw -Encoding UTF8)) |
        ForEach-Object { $migradas[$_.Value.ToUpperInvariant()] = 1 }
}

# ── Clasificación: tablas reales frente a posible ruido ────────────────────────────────────────────────
$reConocida = '^(SFEP_|API_|FGP_|fepapp_|Trabajos_)|UltimoAno$'
$filas = foreach ($o in $tablas.Values) {
    $zonasLee = $o.Lee.Keys | ForEach-Object { ($_ -split '\|')[0] } | Sort-Object -Unique
    $zonasEsc = $o.Escribe.Keys | ForEach-Object { ($_ -split '\|')[0] } | Sort-Object -Unique
    [pscustomobject]@{
        Tabla        = $o.Nombre
        Conocida     = [bool]($o.Nombre -match $reConocida)
        UsaApiNueva  = [bool]$migradas[$o.Nombre.ToUpperInvariant()]
        FicherosLee  = $o.Lee.Count
        FicherosEscribe = $o.Escribe.Count
        ZonasLee     = $zonasLee -join ','
        ZonasEscribe = $zonasEsc -join ','
        Operaciones  = ($o.Operaciones.Keys | Sort-Object) -join ','
        NumColumnas  = $o.Columnas.Count
        Columnas     = ($o.Columnas.Keys | Sort-Object) -join ' '
        EjemploLee   = (@($o.Lee.Keys | ForEach-Object { ($_ -split '\|')[1] } | Sort-Object) | Select-Object -First 3) -join ' ; '
        EjemploEscribe = (@($o.Escribe.Keys | ForEach-Object { ($_ -split '\|')[1] } | Sort-Object) | Select-Object -First 3) -join ' ; '
    }
}
$filas = $filas | Sort-Object @{ e = 'Conocida'; Descending = $true }, @{ e = { $_.FicherosLee + $_.FicherosEscribe }; Descending = $true }, Tabla

$csv = Join-Path $Salida 'catalogo-tablas.csv'
$filas | Export-Csv $csv -NoTypeInformation -Delimiter ';' -Encoding UTF8

# ── Resumen en Markdown ────────────────────────────────────────────────────────────────────────────────
$conocidas = @($filas | Where-Object Conocida)
$dudosas = @($filas | Where-Object { -not $_.Conocida })
$sb = New-Object Text.StringBuilder
[void]$sb.AppendLine('# Catálogo de tablas de la BD FEP (según el SQL de la web actual)')
[void]$sb.AppendLine()
[void]$sb.AppendLine("Generado con ``tools/inventariar-bd.ps1`` el $(Get-Date -Format 'dd/MM/yyyy') a partir de $($ficheros.Count) ficheros .asp/.inc " +
    "(solo lectura; sin ficheros de conexión, sin datos). Es una aproximación: el SQL está concatenado en VBScript, así " +
    "que puede faltar alguna columna o tabla. Sirve para saber qué tablas necesita cada módulo; no sustituye al esquema real.")
[void]$sb.AppendLine()
[void]$sb.AppendLine("- Tablas con prefijo conocido (``SFEP_``, ``API_``, ``FGP_``, ``fepapp_``…) o vistas ``*UltimoAno``: **$($conocidas.Count)**")
[void]$sb.AppendLine("- De ellas, usadas por los endpoints ya migrados en web-fep-002: **$(@($conocidas | Where-Object UsaApiNueva).Count)**")
[void]$sb.AppendLine("- Escritas desde la web pública (no gestión): **$(@($conocidas | Where-Object { $_.ZonasEscribe -match 'publica' }).Count)**")
[void]$sb.AppendLine("- Otros nombres tras FROM/JOIN, sin prefijo conocido (revisar: pueden ser tablas, vistas o ruido): **$($dudosas.Count)**")
[void]$sb.AppendLine()
[void]$sb.AppendLine('Detalle completo (columnas y ficheros de ejemplo) en `catalogo-tablas.csv`.')
[void]$sb.AppendLine()
[void]$sb.AppendLine('## Tablas')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| Tabla | API nueva | Ficheros que leen | Ficheros que escriben | Zonas que escriben | Operaciones | Columnas vistas |')
[void]$sb.AppendLine('|---|---|---:|---:|---|---|---:|')
foreach ($r in $conocidas) {
    [void]$sb.AppendLine("| ``$($r.Tabla)`` | $(if ($r.UsaApiNueva) { 'sí' } else { '' }) | $($r.FicherosLee) | $($r.FicherosEscribe) | $($r.ZonasEscribe) | $($r.Operaciones) | $($r.NumColumnas) |")
}
[void]$sb.AppendLine()
[void]$sb.AppendLine('## Otros nombres a revisar')
[void]$sb.AppendLine()
[void]$sb.AppendLine(($dudosas | ForEach-Object { "``$($_.Tabla)`` ($($_.FicherosLee + $_.FicherosEscribe))" }) -join ' · ')
[IO.File]::WriteAllText((Join-Path $Salida 'catalogo-tablas.md'), $sb.ToString(), (New-Object Text.UTF8Encoding($false)))

"Ficheros analizados: $($ficheros.Count). Tablas conocidas: $($conocidas.Count). A revisar: $($dudosas.Count)."
"Salida: $csv y catalogo-tablas.md"
