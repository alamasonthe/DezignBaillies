CREATE SEQUENCE dbo.Changed AS int START WITH 1 INCREMENT BY 1
CREATE SYNONYM dbo.Moved FOR dbo.Customers
GO
CREATE SCHEMA sales
GO
CREATE TABLE dbo.Countries (Id smallint NOT NULL PRIMARY KEY, Name varchar(50) NOT NULL)
CREATE TABLE dbo.Customers
(
    Id int IDENTITY NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    Name varchar(60) NULL,
    Email varchar(200) NULL,
    Balance int NOT NULL DEFAULT 5,
    Short varchar(50) NULL,
    Status int NOT NULL CONSTRAINT DF_Status DEFAULT 1,
    CountryId smallint NULL CONSTRAINT FK_Customers_Countries REFERENCES dbo.Countries,
    OldName nvarchar(40) NULL DEFAULT N'none',
    Total AS Balance * 2,
    Loud AS UPPER(Name),
    CONSTRAINT CK_Balance CHECK (Balance >= 0),
    CONSTRAINT CK_Old CHECK (OldName <> N''),
    CONSTRAINT UQ_Old_Email UNIQUE (Email)
)
CREATE INDEX IX_Name ON dbo.Customers (Name)
CREATE INDEX IX_Gone ON dbo.Customers (Total)
CREATE TABLE sales.Orders
(
    Id int NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    CustomerId int NOT NULL CONSTRAINT FK_Orders_Customers REFERENCES dbo.Customers,
    Amount decimal(9,2) NOT NULL,
    Day datetime NOT NULL
)
CREATE TABLE sales.Lines (OrderId int NOT NULL CONSTRAINT FK_Lines_Orders REFERENCES sales.Orders, Position int NOT NULL, Quantity int NOT NULL, CONSTRAINT PK_Lines PRIMARY KEY (OrderId, Position))
CREATE TABLE dbo.Obsolete (Id int NOT NULL PRIMARY KEY, CustomerId int NULL CONSTRAINT FK_Obsolete REFERENCES dbo.Customers, Text varchar(max) NULL)
CREATE TABLE dbo.States (Id int NOT NULL CONSTRAINT PK_States PRIMARY KEY, CustomerId int NULL, OtherId int NULL CONSTRAINT CK_Other CHECK (OtherId > 0))
GO
CREATE VIEW dbo.CustomerNames AS SELECT * FROM dbo.Customers
GO
CREATE VIEW dbo.Bound WITH SCHEMABINDING AS SELECT CustomerId, SUM(Amount) AS Amount, COUNT_BIG(*) AS Orders FROM sales.Orders GROUP BY CustomerId
GO
CREATE UNIQUE CLUSTERED INDEX IX_Bound ON dbo.Bound (CustomerId)
GO
CREATE VIEW dbo.ObsoleteView AS SELECT Id FROM dbo.Obsolete
GO
CREATE VIEW dbo.Kept WITH SCHEMABINDING AS SELECT Id, Name FROM dbo.Customers
GO
CREATE FUNCTION dbo.OrdersOf(@customer int) RETURNS int AS BEGIN RETURN 1 END
GO
CREATE PROCEDURE sales.AddOrder @customer int AS SELECT 1
GO
CREATE TRIGGER sales.TR_Orders ON sales.Orders AFTER INSERT AS SELECT 1
GO
INSERT INTO dbo.Countries VALUES (1, 'France'), (2, 'Japan')
INSERT INTO dbo.Customers (Name, Email, Balance, Short, CountryId) VALUES ('Ada', 'a@x', 10, 'abc', 1), ('Bob', 'b@x', 0, 'def', 2), ('Eve', NULL, 7, NULL, NULL)
INSERT INTO dbo.Obsolete VALUES (1, 1, 'text')
INSERT INTO dbo.States VALUES (1, 1, 5)
GO
DISABLE TRIGGER sales.TR_Orders ON sales.Orders
GO
INSERT INTO sales.Orders VALUES (1, 1, 12.5, '2025-05-01T00:00:00'), (2, 1, 1.25, '2025-06-01T00:00:00'), (3, 2, 9, '2025-07-01T00:00:00')
GO
ENABLE TRIGGER sales.TR_Orders ON sales.Orders
GO
INSERT INTO sales.Lines VALUES (1, 1, 5), (1, 2, 3), (3, 1, 1)
GO
CREATE FUNCTION dbo.IsValid(@value int) RETURNS bit AS BEGIN RETURN 1 - 0 END
GO
CREATE TABLE dbo.Details
(
    Id int NOT NULL CONSTRAINT PK_Details PRIMARY KEY CLUSTERED,
    Code varchar(20) NOT NULL,
    Label varchar(20) COLLATE Latin1_General_BIN NULL,
    Quantity int NOT NULL CONSTRAINT CK_Valid CHECK (dbo.IsValid(Quantity) = 1)
)
CREATE INDEX IX_Off ON dbo.Details (Label)
GO
CREATE VIEW dbo.Labels WITH SCHEMABINDING AS SELECT Id, Label FROM dbo.Details
GO
CREATE TRIGGER dbo.TR_Labels ON dbo.Labels INSTEAD OF UPDATE AS SET NOCOUNT ON
