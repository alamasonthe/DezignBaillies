CREATE SCHEMA sales
GO
CREATE TABLE dbo.Customers (Id int NOT NULL)
CREATE TABLE dbo.Orders (Id int NOT NULL, CustomerId int NOT NULL, Place geography NULL)
CREATE TABLE sales.Customers (Id int NOT NULL)
CREATE TABLE dbo.Gone (Id int NOT NULL)
GO
CREATE FUNCTION dbo.Twice (@Id int) RETURNS int AS BEGIN RETURN @Id * 2 END
GO
CREATE FUNCTION dbo.Lines (@Id int) RETURNS TABLE AS RETURN SELECT Id FROM dbo.Customers WHERE Id = @Id
GO
CREATE SYNONYM sales.Clients FOR Links.dbo.Customers
CREATE SYNONYM sales.Remote FOR [Shop].sales.Orders
GO
CREATE VIEW dbo.Direct AS SELECT c.Id, o.Id AS OrderId FROM Customers c JOIN dbo.Orders o ON o.CustomerId = c.Id
GO
CREATE VIEW sales.Names WITH ENCRYPTION AS SELECT Id FROM Customers
GO
CREATE VIEW dbo.Nested AS WITH Found AS (SELECT Id FROM dbo.Direct) SELECT f.Id FROM Found f JOIN sales.Names n ON n.Id = f.Id JOIN sales.Customers c ON c.Id = f.Id
GO
CREATE VIEW dbo.Bound WITH SCHEMABINDING AS SELECT Id, CustomerId FROM dbo.Orders
GO
CREATE VIEW dbo.Synonyms AS SELECT c.Id, r.Number FROM sales.Clients c CROSS JOIN sales.Remote r
GO
CREATE VIEW dbo.SameDatabase AS SELECT Id FROM Links.dbo.Orders
GO
CREATE VIEW dbo.OtherDatabase AS SELECT Number FROM Shop.sales.Orders
GO
CREATE VIEW dbo.Methods AS SELECT Place.STAsText() AS Text FROM dbo.Orders
GO
CREATE VIEW dbo.Constant AS SELECT 1 AS Number
GO
CREATE VIEW dbo.Functions AS SELECT dbo.Twice(o.Id) AS Id FROM dbo.Orders o CROSS APPLY dbo.Lines(o.Id) l
GO
CREATE VIEW dbo.Broken AS SELECT Id FROM dbo.Gone
GO
DROP TABLE dbo.Gone
CREATE USER limited
GRANT SELECT ON dbo.Direct TO limited
GRANT VIEW DEFINITION TO limited
