USE master;
GO

IF DB_ID('SmartHomeDB') IS NULL
BEGIN
    CREATE DATABASE SmartHomeDB;
END;
GO

USE SmartHomeDB;
GO

SELECT DB_NAME() AS CurrentDatabase;