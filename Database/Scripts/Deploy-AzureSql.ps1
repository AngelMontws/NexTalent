<#
.SYNOPSIS
    Despliega de forma idempotente la base de datos NexTalentDb en Azure SQL Database (PaaS)
    o en una instancia SQL Server remota.

.EXAMPLE
    .\Database\Scripts\Deploy-AzureSql.ps1 `
        -Server "tu-servidor.database.windows.net" `
        -Database "NexTalentDb" `
        -User "sqladmin" `
        -Password "TuPasswordSeguro!"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Server,

    [Parameter(Mandatory = $false)]
    [string]$Database = "NexTalentDb",

    [Parameter(Mandatory = $true)]
    [string]$User,

    [Parameter(Mandatory = $true)]
    [string]$Password,

    [switch]$TrustServerCertificate
)

$ErrorActionPreference = "Stop"
$dirScripts = $PSScriptRoot

$scripts = @(
    "00_Crear_Esquemas_Azure.sql",
    "01_Produccion_Idempotente_Identidad.sql",
    "01_Produccion_Idempotente_Vacantes.sql",
    "01_Produccion_Idempotente_Postulaciones.sql",
    "01_Produccion_Idempotente_Notificaciones.sql",
    "02_Objetos_Extra.sql"
)

$argsComunes = @("-S", $Server, "-d", $Database, "-U", $User, "-P", $Password, "-I", "-b", "-N")
if ($TrustServerCertificate) {
    $argsComunes += "-C"
}

foreach ($archivo in $scripts) {
    $ruta = Join-Path $dirScripts $archivo
    if (-not (Test-Path $ruta)) {
        throw "No se encontró el script requerido: $ruta"
    }

    Write-Host ">>> Ejecutando $archivo en $Server/$Database..." -ForegroundColor Cyan
    & sqlcmd @argsComunes -i $ruta
    if ($LASTEXITCODE -ne 0) {
        throw "Error al ejecutar $archivo (código de salida: $LASTEXITCODE)."
    }
}

Write-Host ">>> Verificando integridad post-despliegue..." -ForegroundColor Cyan
$verificacion = @"
SELECT SCHEMA_NAME(schema_id) AS Esquema, COUNT(*) AS Tablas
FROM sys.tables
GROUP BY SCHEMA_NAME(schema_id)
ORDER BY Esquema;

SELECT 'FKs_InterEsquema' AS Validacion, COUNT(*) AS Total
FROM sys.foreign_keys fk
JOIN sys.tables tp ON fk.parent_object_id = tp.object_id
JOIN sys.tables tr ON fk.referenced_object_id = tr.object_id
WHERE tp.schema_id <> tr.schema_id;

SELECT
    CASE WHEN OBJECT_ID(N'[identidad].[foto_usuario]', N'U') IS NOT NULL THEN 1 ELSE 0 END AS TablaFotoUsuarioOk,
    CASE WHEN OBJECT_ID(N'[vacantes].[sp_BuscarVacantes]', N'P') IS NOT NULL THEN 1 ELSE 0 END AS SpBuscarOk,
    CASE WHEN OBJECT_ID(N'[vacantes].[sp_ContarFiltrosVacantes]', N'P') IS NOT NULL THEN 1 ELSE 0 END AS SpContarFiltrosOk,
    CASE WHEN OBJECT_ID(N'[postulaciones].[vw_IndiceRespuestaEmpresa]', N'V') IS NOT NULL THEN 1 ELSE 0 END AS VistaIndiceRespuestaOk,
    CASE WHEN OBJECT_ID(N'[postulaciones].[TR_HistorialEstado_Inmutable]', N'TR') IS NOT NULL THEN 1 ELSE 0 END AS TriggerHistorialOk;
"@

& sqlcmd @argsComunes -W -Q $verificacion
if ($LASTEXITCODE -ne 0) {
    throw "Error durante la verificación post-despliegue."
}

Write-Host "Despliegue de base de datos completado correctamente en $Server/$Database." -ForegroundColor Green
