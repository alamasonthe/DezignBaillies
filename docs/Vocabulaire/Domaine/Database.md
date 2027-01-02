# Database

Cette catégorie décrit la base de données relationnelle, telle qu’elle existe dans tout système de gestion de base de données relationnelle.

`Database` est le centre du vocabulaire. Une base a une structure, et une connexion qui permet d’y accéder. Les perspectives, les favoris et les diagrammes, décrits dans [Tooling](Tooling.md), sont rattachés à une base.

Une source écrite `VUE` ou `VUE.COLONNE` est une vue de l’ISO/IEC 9075-11, décrite dans [Information schema](../References/InformationSchema.md).

## Base et structure

| Terme | Définition | Source |
| --- | --- | --- |
| `Database` | Ensemble de données organisé selon une structure qui décrit ces données et leurs relations. | ISO/IEC 2382-17, [17.01.01](<https://cdn.standards.iteh.ai/samples/7260/02974319fbf341e595dcc322d91ad853/ISO-IEC-2382-17-1996.pdf>). ISO/IEC 9075 : [`INFORMATION_SCHEMA_CATALOG_NAME.CATALOG_NAME`](../References/InformationSchema.md#information_schema_catalog_name) |
| `Structure` | « All data descriptions (table definitions, constraints, comments, etc.) for a given database » : toutes les descriptions de données d’une base, par exemple ses définitions de tables, ses contraintes et ses commentaires. | (PostgreSQL, Glossary) |
| `SchemaName` | Texte, parfois absent, qui précède le nom d’un objet pour l’atteindre par SQL, par exemple `dbo`. | (ISO/IEC 9075-11, TABLES.TABLE_SCHEMA) |
| `DatabaseObject` | « One of the components of a database, such as a table, index, or stored procedure » : un des composants d’une base, par exemple une table, un index ou une procédure stockée. | (Microsoft TechNet Wiki, SQL Server Glossary) |
| `Connection` | Ligne de communication ouverte entre l’application et la base. | PostgreSQL, [Glossary, Connection](https://www.postgresql.org/docs/18/glossary.html) |
| `ConnectionSettings` | Réglages nécessaires pour ouvrir la connexion d’une base. La solution les conserve avec la base. | `Connection` et [`Settings`](../Transverse.md) |
| `DatabaseManagementSystem` | Système qui permet de définir, de créer, de manipuler et de gérer des bases de données. | ISO/IEC 2382-17, [17.01.03](<https://cdn.standards.iteh.ai/samples/7260/02974319fbf341e595dcc322d91ad853/ISO-IEC-2382-17-1996.pdf>) |
| `DatabaseObjectType` | Énumération des types de `DatabaseObject`. | `DatabaseObject` |

## Table et colonne

| Terme | Définition | Source |
| --- | --- | --- |
| `Table` | « A table is a collection of rows having one or more columns » : un ensemble de lignes qui ont une ou plusieurs colonnes. | (ISO/IEC 9075-2:1999, 4.16) |
| `Column` | « A column has a name and a declared type » : une colonne a un nom et un type déclaré. La norme réserve `field` aux types de ligne. | (ISO/IEC 9075-2:1999, 4.15) |
| `OrdinalPosition` | Rang de la colonne dans sa table. Le premier est 1. | [`COLUMNS.ORDINAL_POSITION`](../References/InformationSchema.md#columns) |
| `DataType` | « Data type of the column » : type de données de la colonne. | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.DATA_TYPE) |
| `IsNullable` | « `YES` if the column is possibly nullable, `NO` if it is known not nullable » : indique si la colonne peut être sans valeur. | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.IS_NULLABLE) |
| `ColumnDefault` | « Default expression of the column » : expression qui donne la valeur par défaut de la colonne. | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.COLUMN_DEFAULT) |
| `IsAutoIncrement` | « generated automatically from an implicit sequence » : indique si la base numérote elle-même la colonne pour chaque nouvelle ligne. | (PostgreSQL 18, Identity Columns) |
| `IsGenerated` | « If the column is a generated column, then `ALWAYS`, else `NEVER` » : indique si la colonne est générée à partir d’une expression. | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.IS_GENERATED) |
| `GenerationExpression` | « If the column is a generated column, then the generation expression, else null » : expression d’une colonne générée. | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.GENERATION_EXPRESSION) |

## Clés et contraintes

| Terme | Définition | Source |
| --- | --- | --- |
| `Constraint` | Règle qui porte un nom et que les données d’une table respectent. | [`TABLE_CONSTRAINTS`](../References/InformationSchema.md#table_constraints) |
| `ConstraintType` | Type d’une contrainte : `PrimaryKey`, `ForeignKey`, `UniqueConstraint` ou `CheckConstraint`. | [`TABLE_CONSTRAINTS.CONSTRAINT_TYPE`](../References/InformationSchema.md#table_constraints) |
| `PrimaryKey` | « A special case of a unique constraint defined on a table or other relation that also guarantees that all of the attributes within the primary key do not have null values » : contrainte d’unicité dont les colonnes ne peuvent pas être sans valeur. | (PostgreSQL 18, Glossary, Primary key) |
| `ForeignKey` | Contrainte qui relie des colonnes d’une table à une clé primaire ou à une contrainte d’unicité. | [`REFERENTIAL_CONSTRAINTS`](../References/InformationSchema.md#referential_constraints) |
| `UniqueConstraint` | Contrainte qui interdit deux lignes avec les mêmes valeurs dans ses colonnes. | [`TABLE_CONSTRAINTS.CONSTRAINT_TYPE`](../References/InformationSchema.md#table_constraints) |
| `CheckConstraint` | Contrainte qui impose une condition. | [`CHECK_CONSTRAINTS`](../References/InformationSchema.md#check_constraints) |
| `CheckClause` | Expression de la condition d’une contrainte `CheckConstraint`. | [`CHECK_CONSTRAINTS.CHECK_CLAUSE`](../References/InformationSchema.md#check_constraints) |
| `ReferencingColumn` | Colonne de la table qui porte la clé étrangère. | PostgreSQL, [CREATE TABLE](https://www.postgresql.org/docs/18/sql-createtable.html) |
| `ReferencedTable`, `ReferencedColumn` | Table et colonne que la clé étrangère référence. | PostgreSQL, [CREATE TABLE](https://www.postgresql.org/docs/18/sql-createtable.html) ; usage : [`CONSTRAINT_COLUMN_USAGE`](../References/InformationSchema.md#constraint_column_usage) |
| `DeleteRule` | Ce que la clé étrangère applique quand la ligne référencée est supprimée : `Cascade`, `SetNull`, `SetDefault`, `Restrict` ou `NoAction`. | [`REFERENTIAL_CONSTRAINTS.DELETE_RULE`](../References/InformationSchema.md#referential_constraints) |
| `UpdateRule` | Ce que la clé étrangère applique quand la clé référencée change. Les valeurs sont celles de `DeleteRule`. | [`REFERENTIAL_CONSTRAINTS.UPDATE_RULE`](../References/InformationSchema.md#referential_constraints) |
| `IsSystemNamed` | Indique si le nom de la contrainte a été choisi par le système. | SQL Server, [`sys.key_constraints.is_system_named`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-key-constraints-transact-sql) |

## Index

| Terme | Définition | Source |
| --- | --- | --- |
| `Index` | Objet construit sur des colonnes d’une table, surtout pour accélérer les recherches. | PostgreSQL, [CREATE INDEX](https://www.postgresql.org/docs/18/sql-createindex.html) |
| `IsUnique` | Indique si l’index interdit les doublons. | SQL Server, [`sys.indexes.is_unique`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-indexes-transact-sql) |
| `HasFilter` | Indique si l’index ne couvre que les lignes qui respectent une condition. | SQL Server, [`sys.indexes.has_filter`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-indexes-transact-sql) |
| `FilterDefinition` | Expression de cette condition. | SQL Server, [`sys.indexes.filter_definition`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-indexes-transact-sql) |
| `IndexDefinition` | Texte SQL qui crée l’index. | PostgreSQL, [`pg_indexes.indexdef`](https://www.postgresql.org/docs/18/view-pg-indexes.html) |
| `IndexColumn` | Colonne qui fait partie d’un index. | SQL Server, [`sys.index_columns`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-index-columns-transact-sql) |
| `IsDescendingKey` | Indique si la colonne est triée par ordre décroissant dans l’index. | SQL Server, [`sys.index_columns.is_descending_key`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-index-columns-transact-sql) |

## Trigger

| Terme | Définition | Source |
| --- | --- | --- |
| `Trigger` | Action exécutée par la base quand un événement se produit sur une table ou une vue. | [`TRIGGERS`](../References/InformationSchema.md#triggers) |
| `ActionTiming` | Moment où le trigger s’exécute : `Before`, `After` ou `InsteadOf`. | [`TRIGGERS.ACTION_TIMING`](../References/InformationSchema.md#triggers) |
| `EventManipulation` | Événement qui déclenche le trigger : `Insert`, `Update` ou `Delete`. | [`TRIGGERS.EVENT_MANIPULATION`](../References/InformationSchema.md#triggers) |
| `IsDisabled` | Indique si le trigger est désactivé. | SQL Server, [`sys.triggers.is_disabled`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-triggers-transact-sql) |
| `TriggerDefinition` | Texte SQL qui définit le trigger. | SQL Server, [`sys.sql_modules.definition`](https://learn.microsoft.com/en-us/sql/relational-databases/system-catalog-views/sys-sql-modules-transact-sql) |

## Vue, fonction et procédure

| Terme | Définition | Source |
| --- | --- | --- |
| `View` | Table définie par une requête. | [`VIEWS`](../References/InformationSchema.md#views) |
| `ViewDefinition` | Requête qui définit la vue. | [`VIEWS.VIEW_DEFINITION`](../References/InformationSchema.md#views) |
| `Routine` | Fonction ou procédure. | [`ROUTINES`](../References/InformationSchema.md#routines) |
| `RoutineType` | Type d’une routine : `Function` ou `Procedure`. | [`ROUTINES.ROUTINE_TYPE`](../References/InformationSchema.md#routines) |
| `Function` | Routine de type fonction. | [`ROUTINES.ROUTINE_TYPE`](../References/InformationSchema.md#routines) |
| `Procedure` | Routine de type procédure. | [`ROUTINES.ROUTINE_TYPE`](../References/InformationSchema.md#routines) |
| `RoutineDefinition` | Texte source de la routine. | [`ROUTINES.ROUTINE_DEFINITION`](../References/InformationSchema.md#routines) |
| `Parameter` | Argument d’une routine. | [`PARAMETERS.PARAMETER_NAME`](../References/InformationSchema.md#parameters) |
| `ParameterMode` | Sens d’un paramètre : `In`, `Out` ou `InOut`. | [`PARAMETERS.PARAMETER_MODE`](../References/InformationSchema.md#parameters) |

## Usage entre objets

| Terme | Définition | Source |
| --- | --- | --- |
| `TableUsage` | Utilisation d’une table par une vue ou une routine. | [`VIEW_TABLE_USAGE`](../References/InformationSchema.md#view_table_usage), [`ROUTINE_TABLE_USAGE`](../References/InformationSchema.md#routine_table_usage) |
| `ColumnUsage` | Utilisation d’une colonne par une vue ou une routine. | [`VIEW_COLUMN_USAGE`](../References/InformationSchema.md#view_column_usage), [`ROUTINE_COLUMN_USAGE`](../References/InformationSchema.md#routine_column_usage) |
| `RoutineUsage` | Utilisation d’une routine par une vue ou une autre routine. | [`VIEW_ROUTINE_USAGE`](../References/InformationSchema.md#view_routine_usage), [`ROUTINE_ROUTINE_USAGE`](../References/InformationSchema.md#routine_routine_usage) |
| `DependentObject` | Objet qui dépend d’un autre objet de la base. | PostgreSQL, [Dependency Tracking](https://www.postgresql.org/docs/18/ddl-depend.html) |

## Requête

| Terme | Définition | Source |
| --- | --- | --- |
| `ResultSet` | Lignes rendues par une requête. | PostgreSQL, [Glossary, Result set](https://www.postgresql.org/docs/18/glossary.html) |

[Retour au vocabulaire](../index.md)
