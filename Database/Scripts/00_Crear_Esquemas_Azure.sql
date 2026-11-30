/*
 * NexTalent — Database/Scripts/00_Crear_Esquemas_Azure.sql
 * Exclusivo para Azure SQL Database (PaaS), donde no se soporta USE ni CREATE DATABASE
 * desde la base de usuario. Conectarse directamente con -d NexTalentDb.
 */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF SCHEMA_ID(N'identidad') IS NULL EXEC(N'CREATE SCHEMA [identidad]');
IF SCHEMA_ID(N'vacantes') IS NULL EXEC(N'CREATE SCHEMA [vacantes]');
IF SCHEMA_ID(N'postulaciones') IS NULL EXEC(N'CREATE SCHEMA [postulaciones]');
IF SCHEMA_ID(N'notificaciones') IS NULL EXEC(N'CREATE SCHEMA [notificaciones]');
IF SCHEMA_ID(N'HangFire') IS NULL EXEC(N'CREATE SCHEMA [HangFire]');
IF SCHEMA_ID(N'HangFireVacantes') IS NULL EXEC(N'CREATE SCHEMA [HangFireVacantes]');
GO
