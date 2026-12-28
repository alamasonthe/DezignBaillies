CREATE SCHEMA sales
GO
CREATE SCHEMA archive
GO
CREATE SCHEMA reports
GO
CREATE TYPE dbo.Code FROM nvarchar(12) NOT NULL
GO
CREATE TABLE sales.Customers
(
    Id int NOT NULL CONSTRAINT PK_SalesCustomers PRIMARY KEY,
    Code dbo.Code,
    Name nvarchar(50) NOT NULL,
    Notes varchar(max) NULL,
    SponsorId int NULL CONSTRAINT FK_Sponsor REFERENCES sales.Customers (Id)
)
CREATE TABLE archive.Customers
(
    Id int NOT NULL,
    OriginId int NOT NULL CONSTRAINT FK_Origin REFERENCES sales.Customers (Id)
)
CREATE TABLE sales.Orders
(
    Number int NOT NULL,
    Year smallint NOT NULL,
    Price decimal(10, 2) NOT NULL,
    Tax AS Price * 0.2,
    Place geography NULL,
    CreatedAt datetime2(3) NOT NULL,
    CONSTRAINT PK_Orders PRIMARY KEY (Year, Number)
)
CREATE TABLE sales.[Order ]]lines]
(
    OrderNumber int NOT NULL,
    OrderYear smallint NOT NULL,
    Line int NOT NULL,
    CONSTRAINT FK_Lines_Orders FOREIGN KEY (OrderYear, OrderNumber) REFERENCES sales.Orders (Year, Number)
)
GO
CREATE TABLE dbo.Prices
(
    Id int NOT NULL PRIMARY KEY CLUSTERED,
    StartsAt datetime2 GENERATED ALWAYS AS ROW START NOT NULL,
    EndsAt datetime2 GENERATED ALWAYS AS ROW END NOT NULL,
    PERIOD FOR SYSTEM_TIME (StartsAt, EndsAt)
) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo.PricesHistory))
CREATE TABLE dbo.sysdiagrams (Id int)
EXEC sys.sp_addextendedproperty 'microsoft_database_tools_support', 1, 'SCHEMA', 'dbo', 'TABLE', 'sysdiagrams'
GO
CREATE VIEW dbo.CustomerNames AS SELECT Name, Code, Id * 2 AS Twice FROM sales.Customers
GO
CREATE VIEW reports.Secret WITH ENCRYPTION AS SELECT Number FROM sales.Orders
GO
CREATE TYPE dbo.Lines AS TABLE (Id int)
GO
CREATE PROCEDURE sales.AddOrder
    @Code dbo.Code,
    @Price decimal(10, 2),
    @Lines dbo.Lines READONLY,
    @Number int OUTPUT,
    @Rows cursor VARYING OUTPUT
AS SELECT 1
GO
CREATE PROCEDURE sales.AddOrder;2 @Other int AS SELECT 2
GO
CREATE PROCEDURE reports.Hidden WITH ENCRYPTION AS SELECT 1
GO
CREATE PROCEDURE dbo.sp_creatediagram AS SELECT 1
GO
EXEC sys.sp_addextendedproperty 'microsoft_database_tools_support', 1, 'SCHEMA', 'dbo', 'PROCEDURE', 'sp_creatediagram'
GO
GRANT EXECUTE ON sales.AddOrder TO limited
GRANT SELECT ON dbo.CustomerNames TO limited
GRANT SELECT ON sales.Orders TO limited
GRANT SELECT ON archive.Customers TO limited
