/*
    Payani: create one database per microservice on a single SQL Server instance.

    Run in SSMS (connected as sa or another sysadmin) or with sqlcmd:
        sqlcmd -C -S localhost,1433 -U sa -P "<password>" -i 00-create-databases.sql

    The script is idempotent: running it again changes nothing.
    Tables are created later by each service's EF Core migrations (or the matching scripts in infra/sql/<service>/).
*/
SET NOCOUNT ON;
GO

DECLARE @databases TABLE (Name sysname NOT NULL PRIMARY KEY);
INSERT INTO @databases (Name)
VALUES (N'IdentityDb'), (N'FleetDb'), (N'TripDb'), (N'BookingDb'),
       (N'PaymentDb'), (N'TrackingDb'), (N'NotifyDb'), (N'ReportDb');

DECLARE @name sysname;
DECLARE @sql nvarchar(max);

DECLARE database_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT Name FROM @databases;
OPEN database_cursor;
FETCH NEXT FROM database_cursor INTO @name;

WHILE @@FETCH_STATUS = 0
BEGIN
    IF DB_ID(@name) IS NULL
    BEGIN
        -- Latin1_General_100_CI_AS_SC_UTF8 stores Tamil and Sinhala text correctly in varchar and nvarchar columns.
        SET @sql = N'CREATE DATABASE ' + QUOTENAME(@name) + N' COLLATE Latin1_General_100_CI_AS_SC_UTF8;';
        EXEC (@sql);

        -- Readers do not block writers: important for seat search while bookings are being confirmed.
        SET @sql = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;';
        EXEC (@sql);
        SET @sql = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET ALLOW_SNAPSHOT_ISOLATION ON;';
        EXEC (@sql);

        PRINT N'Created database ' + @name;
    END
    ELSE
    BEGIN
        PRINT N'Database ' + @name + N' already exists';
    END

    FETCH NEXT FROM database_cursor INTO @name;
END

CLOSE database_cursor;
DEALLOCATE database_cursor;
GO
