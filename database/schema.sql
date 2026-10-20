-- FactoryPulse — SQL Server schema (Phase 2)
-- Run against SQL Server Express / Docker. The Collector will use EF Core later;
-- this script documents the intended relational design.

IF DB_ID(N'FactoryPulse') IS NULL
    CREATE DATABASE FactoryPulse;
GO

USE FactoryPulse;
GO

CREATE TABLE dbo.Machines (
    Id        INT IDENTITY(1,1) PRIMARY KEY,
    Code      NVARCHAR(50)  NOT NULL UNIQUE,   -- LINE01
    Name      NVARCHAR(200) NOT NULL,
    IsActive  BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.Tags (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    MachineId     INT NOT NULL REFERENCES dbo.Machines(Id),
    TagName       NVARCHAR(100) NOT NULL UNIQUE, -- LINE01.Temperature
    DisplayName   NVARCHAR(200) NOT NULL,
    Unit          NVARCHAR(20)  NOT NULL DEFAULT '',
    WarningLow    FLOAT NULL,
    CriticalLow   FLOAT NULL,
    WarningHigh   FLOAT NULL,
    CriticalHigh  FLOAT NULL
);

CREATE TABLE dbo.SensorReadings (
    Id         BIGINT IDENTITY(1,1) PRIMARY KEY,
    TagId      INT NOT NULL REFERENCES dbo.Tags(Id),
    [Value]    FLOAT NOT NULL,
    [Timestamp] DATETIME2 NOT NULL
);
CREATE INDEX IX_SensorReadings_Tag_Timestamp ON dbo.SensorReadings(TagId, [Timestamp]);

CREATE TABLE dbo.Products (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    Code           NVARCHAR(50) NOT NULL UNIQUE,
    Name           NVARCHAR(200) NOT NULL,
    IdealCycleTime FLOAT NOT NULL DEFAULT 0  -- seconds per unit, for OEE performance
);

CREATE TABLE dbo.WorkOrders (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    ProductId   INT NOT NULL REFERENCES dbo.Products(Id),
    MachineId   INT NOT NULL REFERENCES dbo.Machines(Id),
    TargetQty   INT NOT NULL,
    ProducedQty INT NOT NULL DEFAULT 0,
    RejectQty   INT NOT NULL DEFAULT 0,
    [Status]    NVARCHAR(20) NOT NULL DEFAULT 'Planned', -- Planned / Running / Completed / Cancelled
    StartTime   DATETIME2 NULL,
    EndTime     DATETIME2 NULL
);

CREATE TABLE dbo.Alarms (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    TagId          INT NOT NULL REFERENCES dbo.Tags(Id),
    Severity       NVARCHAR(20) NOT NULL, -- Warning / Critical
    [Message]      NVARCHAR(500) NOT NULL,
    [Value]        FLOAT NOT NULL,
    TriggeredAt    DATETIME2 NOT NULL,
    AcknowledgedAt DATETIME2 NULL,
    AcknowledgedBy NVARCHAR(100) NULL
);
CREATE INDEX IX_Alarms_TriggeredAt ON dbo.Alarms(TriggeredAt);

CREATE TABLE dbo.DowntimeEvents (
    Id        INT IDENTITY(1,1) PRIMARY KEY,
    MachineId INT NOT NULL REFERENCES dbo.Machines(Id),
    Reason    NVARCHAR(100) NOT NULL, -- Ariza / Malzeme Bekleme / Bakim / Kalite
    StartTime DATETIME2 NOT NULL,
    EndTime   DATETIME2 NULL
);

CREATE TABLE dbo.Users (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    Username     NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(500) NOT NULL,
    [Role]       NVARCHAR(20) NOT NULL DEFAULT 'Operator' -- Operator / Engineer / Admin
);
GO

-- Seed: filling line + tags
INSERT INTO dbo.Machines (Code, Name) VALUES ('LINE01', 'Dolum Hattı 1');
DECLARE @m INT = SCOPE_IDENTITY();

INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit, WarningHigh, CriticalHigh) VALUES (@m, 'LINE01.Temperature', 'Tank Sıcaklığı', '°C', 80, 90);
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit, WarningLow, CriticalLow, WarningHigh, CriticalHigh) VALUES (@m, 'LINE01.Pressure', 'Hat Basıncı', 'bar', 2.5, 2.0, 7.5, 8.0);
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit) VALUES (@m, 'LINE01.Speed', 'Hat Hızı', 'adet/dk');
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit) VALUES (@m, 'LINE01.BottleCount', 'Üretilen Şişe', 'adet');
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit) VALUES (@m, 'LINE01.RejectCount', 'Fire Şişe', 'adet');
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit) VALUES (@m, 'LINE01.MotorStatus', 'Motor Durumu', '');
INSERT INTO dbo.Tags (MachineId, TagName, DisplayName, Unit, WarningHigh, CriticalHigh) VALUES (@m, 'LINE01.Vibration', 'Motor Titreşimi', 'mm/s', 7, 10);
GO
