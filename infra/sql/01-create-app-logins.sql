/*
    Payani: one SQL login per service, each allowed into its own database only.
    This enforces "no service reads another service's database" at the database level.

    Optional for local development (the services can use sa there); required for staging and production.

    Run in SSMS with SQLCMD mode turned on (Query menu > SQLCMD Mode), after 00-create-databases.sql.
    Set the password first; never commit a real value:
*/
:setvar AppPassword "Change_Me_Service#2026"

SET NOCOUNT ON;
GO

DECLARE @services TABLE (LoginName sysname NOT NULL PRIMARY KEY, DatabaseName sysname NOT NULL);
INSERT INTO @services (LoginName, DatabaseName)
VALUES (N'payani_identity', N'IdentityDb'),
       (N'payani_fleet', N'FleetDb'),
       (N'payani_trip', N'TripDb'),
       (N'payani_booking', N'BookingDb'),
       (N'payani_payment', N'PaymentDb'),
       (N'payani_tracking', N'TrackingDb'),
       (N'payani_notification', N'NotifyDb'),
       (N'payani_reporting', N'ReportDb');

DECLARE @login sysname, @database sysname, @sql nvarchar(max);
DECLARE @password nvarchar(128) = N'$(AppPassword)';

DECLARE service_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT LoginName, DatabaseName FROM @services;
OPEN service_cursor;
FETCH NEXT FROM service_cursor INTO @login, @database;

WHILE @@FETCH_STATUS = 0
BEGIN
    IF SUSER_ID(@login) IS NULL
    BEGIN
        SET @sql = N'CREATE LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + QUOTENAME(@password, '''')
                 + N', DEFAULT_DATABASE = ' + QUOTENAME(@database) + N', CHECK_POLICY = ON;';
        EXEC (@sql);
        PRINT N'Created login ' + @login;
    END

    -- The service owns its schema changes (EF Core migrations), so it gets db_owner on its own database only.
    SET @sql = N'USE ' + QUOTENAME(@database) + N';
        IF USER_ID(' + QUOTENAME(@login, '''') + N') IS NULL
            CREATE USER ' + QUOTENAME(@login) + N' FOR LOGIN ' + QUOTENAME(@login) + N';
        ELSE
            ALTER USER ' + QUOTENAME(@login) + N' WITH LOGIN = ' + QUOTENAME(@login) + N';
        ALTER ROLE db_owner ADD MEMBER ' + QUOTENAME(@login) + N';';
    EXEC (@sql);
    PRINT N'Granted ' + @login + N' access to ' + @database;

    FETCH NEXT FROM service_cursor INTO @login, @database;
END

CLOSE service_cursor;
DEALLOCATE service_cursor;
GO
