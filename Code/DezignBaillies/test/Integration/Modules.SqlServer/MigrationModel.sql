CREATE SCHEMA [odd ]] 'schema']
GO
CREATE SCHEMA sales
GO
CREATE TYPE dbo.Code FROM nvarchar(12) NOT NULL
CREATE SEQUENCE dbo.Numbers AS int START WITH 100 INCREMENT BY 5 MINVALUE 1 MAXVALUE 99999 CYCLE CACHE 20
CREATE SEQUENCE dbo.Changed AS int START WITH 1 INCREMENT BY 10 NO CACHE
CREATE SYNONYM dbo.Clients FOR dbo.Customers
CREATE SYNONYM dbo.Moved FOR sales.Orders
GO
CREATE FUNCTION dbo.Tax(@value decimal(18,4)) RETURNS decimal(18,4) AS BEGIN RETURN @value * 0.2 END
GO
CREATE TABLE dbo.Countries (Id int NOT NULL CONSTRAINT PK_Countries PRIMARY KEY, Name nvarchar(50) NOT NULL CONSTRAINT UQ_Countries UNIQUE, CapitalId int NULL)
CREATE TABLE dbo.Cities (Id int IDENTITY(10,2) NOT NULL PRIMARY KEY, CountryId int NOT NULL CONSTRAINT FK_Cities_Countries REFERENCES dbo.Countries ON DELETE CASCADE, Name nvarchar(50) COLLATE Latin1_General_BIN NOT NULL, Label AS UPPER(Name) PERSISTED, Taxed AS dbo.Tax(Id), CHECK (LEN(Name) > 1))
ALTER TABLE dbo.Countries ADD CONSTRAINT FK_Countries_Cities FOREIGN KEY (CapitalId) REFERENCES dbo.Cities
CREATE INDEX [IX ]] odd] ON dbo.Cities (Name DESC, CountryId) INCLUDE (Label) WHERE CountryId > 1
CREATE TABLE dbo.Customers
(
    Id int IDENTITY NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Email varchar(200) NULL,
    Balance decimal(12,2) NOT NULL CONSTRAINT DF_Balance DEFAULT 0,
    Short varchar(10) NULL,
    Status int NOT NULL DEFAULT 2,
    CountryId int NULL CONSTRAINT FK_Customers_Countries REFERENCES dbo.Countries,
    Code dbo.Code NOT NULL DEFAULT N'X',
    NewName nvarchar(40) NULL,
    Total AS Balance * 3,
    Loud AS UPPER(Name),
    CONSTRAINT CK_Balance CHECK (Balance >= -10),
    CONSTRAINT UQ_Email UNIQUE (Email)
)
CREATE INDEX IX_Name ON dbo.Customers (Name) INCLUDE (Balance)
CREATE UNIQUE INDEX IX_New ON dbo.Customers (Id, Status)
CREATE TABLE sales.Orders
(
    Id bigint NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    CustomerId int NOT NULL,
    Number int NOT NULL DEFAULT NEXT VALUE FOR dbo.Numbers,
    Amount decimal(18,4) NOT NULL,
    Day date NOT NULL,
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers ON UPDATE CASCADE
)
CREATE TABLE sales.Lines (OrderId bigint NOT NULL CONSTRAINT FK_Lines_Orders REFERENCES sales.Orders, Position int NOT NULL, Quantity int NOT NULL, CONSTRAINT PK_Lines PRIMARY KEY (OrderId, Position))
GO
CREATE TABLE [odd ]] 'schema'].[It's a "table"]
(
    [Key ]] 'one'] int NOT NULL CONSTRAINT [PK ]] 'odd'] PRIMARY KEY,
    [a, b] int NULL CONSTRAINT [CK ' odd] CHECK ([a, b] > 0),
    [c] int NULL,
    [sélect] nvarchar(max) NULL DEFAULT N'it''s'
)
CREATE INDEX [IX 'x'] ON [odd ]] 'schema'].[It's a "table"] ([c]) INCLUDE ([a, b])
CREATE TABLE dbo.Prices (Id int NOT NULL CONSTRAINT PK_Prices PRIMARY KEY, Price money NOT NULL,
    Started datetime2 GENERATED ALWAYS AS ROW START NOT NULL, Ended datetime2 GENERATED ALWAYS AS ROW END NOT NULL, PERIOD FOR SYSTEM_TIME (Started, Ended)) WITH (SYSTEM_VERSIONING = ON)
CREATE TABLE dbo.States (Id int NOT NULL CONSTRAINT PK_States PRIMARY KEY, CustomerId int NULL, OtherId int NULL CONSTRAINT CK_Other CHECK (OtherId > 0))
ALTER TABLE dbo.States WITH NOCHECK ADD CONSTRAINT FK_Untrusted FOREIGN KEY (CustomerId) REFERENCES dbo.Customers
ALTER TABLE dbo.States ADD CONSTRAINT FK_Disabled FOREIGN KEY (OtherId) REFERENCES dbo.Customers
ALTER TABLE dbo.States NOCHECK CONSTRAINT FK_Disabled
GO
CREATE VIEW dbo.CustomerNames AS SELECT * FROM dbo.Customers
GO
CREATE VIEW dbo.Bound WITH SCHEMABINDING AS SELECT CustomerId, SUM(Amount) AS Amount, COUNT_BIG(*) AS Orders FROM sales.Orders GROUP BY CustomerId
GO
CREATE UNIQUE CLUSTERED INDEX IX_Bound ON dbo.Bound (CustomerId)
GO
CREATE VIEW dbo.A_UsesB AS SELECT 1 AS Name
GO
CREATE VIEW dbo.Z_New AS SELECT Name FROM dbo.Countries
GO
CREATE FUNCTION dbo.OrdersOf(@customer int) RETURNS TABLE AS RETURN SELECT Id, Amount FROM sales.Orders WHERE CustomerId = @customer
GO
ALTER VIEW dbo.A_UsesB AS SELECT z.Name, o.Id FROM dbo.Z_New z CROSS APPLY dbo.OrdersOf(1) o
GO
CREATE PROCEDURE sales.AddOrder @customer int, @amount decimal(18,4) = 0 AS
-- CREATE is also a word here
INSERT INTO sales.Orders (Id, CustomerId, Amount, Day) VALUES (NEXT VALUE FOR dbo.Numbers, @customer, @amount, '2026-01-01')
GO
CREATE PROCEDURE dbo.Renamed_old AS SELECT 'it''s'
GO
EXEC sp_rename 'dbo.Renamed_old', 'Renamed'
GO
CREATE TRIGGER sales.TR_Orders ON sales.Orders AFTER INSERT AS SET NOCOUNT ON
GO
CREATE TRIGGER TR_NoSchema ON Customers AFTER UPDATE AS SET NOCOUNT ON
GO
DISABLE TRIGGER dbo.TR_NoSchema ON dbo.Customers
GO
CREATE TRIGGER TR_Db ON DATABASE FOR CREATE_SYNONYM AS SET NOCOUNT ON
GO
CREATE TYPE dbo.Items AS TABLE (Id int NOT NULL)
CREATE PARTITION FUNCTION Years (date) AS RANGE RIGHT FOR VALUES ('2025-01-01')
GO
CREATE FUNCTION dbo.IsValid(@value int) RETURNS bit AS BEGIN RETURN 1 END
GO
CREATE TABLE dbo.Details
(
    Id int IDENTITY NOT NULL CONSTRAINT PK_Details PRIMARY KEY NONCLUSTERED,
    Code varchar(20) NOT NULL CONSTRAINT UQ_Details UNIQUE CLUSTERED,
    Label varchar(30) NULL,
    Quantity int NOT NULL CONSTRAINT CK_Valid CHECK (dbo.IsValid(Quantity) = 1),
    Needed uniqueidentifier NOT NULL,
    Version rowversion NOT NULL,
    Twice AS Quantity * 2 PERSISTED NOT NULL
)
CREATE INDEX IX_Off ON dbo.Details (Label)
ALTER INDEX IX_Off ON dbo.Details DISABLE
CREATE NONCLUSTERED COLUMNSTORE INDEX IX_Columns ON dbo.Details (Quantity, Label)
CREATE TABLE dbo.Tree (Id int NOT NULL CONSTRAINT PK_Tree PRIMARY KEY, ParentId int NULL CONSTRAINT FK_Tree REFERENCES dbo.Tree)
GO
CREATE VIEW dbo.Labels WITH SCHEMABINDING AS SELECT Id, Label FROM dbo.Details
GO
CREATE TRIGGER dbo.TR_Labels ON dbo.Labels INSTEAD OF UPDATE AS SET NOCOUNT ON
GO
DISABLE TRIGGER dbo.TR_Labels ON dbo.Labels
