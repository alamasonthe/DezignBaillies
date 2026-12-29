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
CREATE TABLE dbo.Target (Id int NOT NULL)
CREATE SYNONYM dbo.Run FOR sales.Leaf
CREATE SYNONYM dbo.RunElsewhere FOR Shop.sales.AddOrder
GO
CREATE PROCEDURE sales.Leaf AS SELECT Id FROM Customers
GO
CREATE PROCEDURE dbo.Leaf AS SELECT Id FROM Customers
GO
CREATE PROCEDURE sales.CallsWithoutSchema AS EXEC Leaf
GO
CREATE PROCEDURE dbo.CallsWithoutSchema AS DECLARE @Result int; EXEC @Result = Leaf
GO
CREATE PROCEDURE dbo.CallsSynonyms AS EXEC Run; EXEC dbo.Run
GO
CREATE PROCEDURE dbo.Late AS SELECT Id FROM dbo.Later; EXEC dbo.LaterLeaf; EXEC dbo.NeverCreated; SELECT Id FROM NeverCreatedEither
GO
CREATE TABLE dbo.Later (Id int NOT NULL)
GO
CREATE PROCEDURE dbo.LaterLeaf AS SELECT 1
GO
CREATE PROCEDURE dbo.Writes AS
INSERT INTO dbo.Target SELECT Id FROM dbo.Direct
UPDATE c SET Id = 1 FROM sales.Customers c
DELETE o FROM dbo.Orders o
TRUNCATE TABLE dbo.Later
GO
CREATE PROCEDURE dbo.Merges AS MERGE dbo.Target t USING (SELECT Id FROM sales.Clients) s ON t.Id = s.Id
WHEN MATCHED THEN DELETE WHEN NOT MATCHED THEN INSERT (Id) VALUES (s.Id);
GO
CREATE PROCEDURE dbo.Temporary AS
CREATE TABLE #Found (Id int)
DECLARE @Found TABLE (Id int)
INSERT #Found SELECT Id FROM dbo.Orders
INSERT @Found SELECT Id FROM #Found;
WITH Doubles AS (SELECT Id FROM #Found) DELETE FROM Doubles
SELECT Id INTO #Copy FROM @Found
GO
CREATE PROCEDURE dbo.Dynamic AS DECLARE @Name sysname = 'dbo.Leaf'; EXEC @Name; EXEC ('SELECT Id FROM dbo.Orders'); EXEC sp_executesql N'SELECT Id FROM dbo.Orders'
GO
CREATE PROCEDURE dbo.Hidden WITH ENCRYPTION AS SELECT Id FROM dbo.Orders
GO
CREATE PROCEDURE dbo.Numbered;1 AS SELECT Id FROM dbo.Orders
GO
CREATE PROCEDURE dbo.Numbered;2 AS SELECT Id FROM dbo.Target
GO
CREATE PROCEDURE dbo.Recursive @Level int AS IF @Level > 0 EXEC dbo.Recursive 0; EXEC dbo.RecursiveCaller
GO
CREATE PROCEDURE dbo.RecursiveCaller AS EXEC dbo.Recursive 0; SELECT Id FROM dbo.Target
GO
CREATE PROCEDURE dbo.OtherPlaces AS SELECT Number FROM Shop.sales.Orders; EXEC Shop.sales.AddOrder; EXEC RunElsewhere; EXEC Links..Leaf; SELECT Id FROM Links..Orders
GO
CREATE FUNCTION sales.CountCustomers () RETURNS int AS BEGIN RETURN (SELECT COUNT(*) FROM Customers) END
GO
CREATE FUNCTION dbo.Found () RETURNS @Result TABLE (Id int) AS BEGIN
DECLARE @Read TABLE (Id int); INSERT @Read SELECT Id FROM dbo.Direct; INSERT @Result SELECT Id FROM @Read; INSERT @Result SELECT Id FROM dbo.Lines(1); RETURN END
GO
CREATE FUNCTION dbo.Loops (@Level int) RETURNS int WITH ENCRYPTION AS BEGIN IF @Level > 0 RETURN dbo.Loops(0); RETURN (SELECT COUNT(*) FROM dbo.Target) END
GO
CREATE FUNCTION dbo.Outside () RETURNS int AS BEGIN RETURN dbo.NeverCreated() END
GO
CREATE SYNONYM dbo.CountAlias FOR sales.CountCustomers
GO
CREATE VIEW dbo.UsesFunctions AS SELECT f.Id, dbo.CountAlias() AS Number, dbo.Loops(o.Id) AS Level FROM dbo.Orders o CROSS JOIN dbo.Found() f CROSS JOIN STRING_SPLIT('a', ',') s
GO
CREATE PROCEDURE dbo.CallsFunctions AS DECLARE @Number int = dbo.Twice(1); EXEC @Number = Loops 1; SELECT Id FROM dbo.LateLines()
GO
CREATE FUNCTION dbo.LateLines () RETURNS TABLE AS RETURN SELECT Id FROM dbo.Later
GO
CREATE PROCEDURE dbo.System AS SELECT name FROM sys.tables; EXEC sp_who
GO
CREATE VIEW dbo.CountsOnly AS SELECT COUNT(*) AS Total FROM dbo.Orders
GO
CREATE VIEW dbo.Everything AS SELECT o.*, c.Id * 2 AS Twice FROM dbo.Orders o JOIN dbo.Customers c ON c.Id = o.CustomerId
GO
CREATE VIEW dbo.Doubled AS SELECT c.Id FROM dbo.Customers c JOIN sales.Clients s ON 1 = 1
GO
CREATE PROCEDURE dbo.InsertsAll AS INSERT dbo.Target SELECT Id + CustomerId FROM dbo.Orders
GO
CREATE USER limited
GRANT SELECT ON dbo.Direct TO limited
GRANT VIEW DEFINITION TO limited
