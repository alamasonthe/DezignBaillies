# Database

Cette catégorie décrit la base de données relationnelle, telle qu’elle existe dans tout système de gestion de base de données relationnelle.

`Database` est le centre du vocabulaire. Une base a une structure, et une connexion qui permet d’y accéder.

## Ce que contient le domaine

- Le domaine ne décrit que des notions de la norme ISO/IEC 9075 ou communes à plusieurs SGBDR. Pour un SGBDR qui n’en a pas une, la liste est simplement vide.
- Ce que le domaine ne décrit pas est porté par `SpecificDatabaseObject` et `SpecificDatabaseObjectProperty`. Le module les remplit, et l’interface les affiche sans connaître le SGBDR.
- À l’affichage, une catégorie n’est visible que si elle contient au moins un objet.

## Base de données

| Terme | Définition | Source |
| --- | --- | --- |
| `Database` | Ensemble de données organisé selon une structure qui décrit ces données et leurs relations. | ISO/IEC 2382-17, [17.01.01](<https://cdn.standards.iteh.ai/samples/7260/02974319fbf341e595dcc322d91ad853/ISO-IEC-2382-17-1996.pdf>). ISO/IEC 9075 : [`INFORMATION_SCHEMA_CATALOG_NAME.CATALOG_NAME`](../References/InformationSchema.md#information_schema_catalog_name) |
| `Structure` | « All data descriptions (table definitions, constraints, comments, etc.) for a given database » | (PostgreSQL, Glossary) |
| `SchemaName` | Texte, parfois absent, qui précède le nom d’un objet pour l’atteindre en SQL, par exemple `dbo`. Ce n’est pas une notion du domaine. | (ISO/IEC 9075-11, TABLES.TABLE_SCHEMA) |
| `Connection` | « An established line of communication between a client process and a backend process… » | (PostgreSQL, Glossary) |
| `DatabaseManagementSystem` | Système qui permet de définir, de créer, de manipuler et de gérer des bases de données. | ISO/IEC 2382-17, [17.01.03](<https://cdn.standards.iteh.ai/samples/7260/02974319fbf341e595dcc322d91ad853/ISO-IEC-2382-17-1996.pdf>) |
| `DatabaseObject` | « One of the components of a database, such as a table, index, or stored procedure » | (Microsoft TechNet Wiki, SQL Server Glossary) |
| `DatabaseObjectType` | Énumération des types de `DatabaseObject`. | `DatabaseObject` |
| `SpecificDatabaseObject` | `DatabaseObject` que le domaine ne décrit pas : le module donne son type et ses propriétés. | `DatabaseObject` |
| `SpecificDatabaseObjectProperty` | Détail d’un `DatabaseObject` que le domaine ne décrit pas : un nom et une valeur, donnés par le module. | `DatabaseObject` |

## Table et colonne

| Terme | Définition | Source |
| --- | --- | --- |
| `Table` | « A table is a collection of rows having one or more columns » | (ISO/IEC 9075-2:1999, 4.16) |
| `Column` | « A column has a name and a declared type ». La norme réserve `field` aux types de ligne. | (ISO/IEC 9075-2:1999, 4.15) |
| `DataType` | « Data type of the column » | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.DATA_TYPE) |
| `IsNullable` | « `YES` if the column is possibly nullable, `NO` if it is known not nullable » | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.IS_NULLABLE) |
| `ColumnDefault` | « Default expression of the column » | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.COLUMN_DEFAULT) |
| `IsAutoIncrement` | « generated automatically from an implicit sequence » : indique si la base numérote elle-même la colonne pour chaque nouvelle ligne. | (PostgreSQL 18, Identity Columns) |
| `IsGenerated` | « If the column is a generated column, then `ALWAYS`, else `NEVER` » | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.IS_GENERATED) |
| `GenerationExpression` | « If the column is a generated column, then the generation expression, else null » | (PostgreSQL 18, Information Schema, columns ; vue de l’ISO/IEC 9075-11, COLUMNS.GENERATION_EXPRESSION) |

## Clés et contraintes

| Terme | Définition | Source |
| --- | --- | --- |
| `Constraint` | « A restriction on the values of data allowed within a table, or in attributes of a domain » | (PostgreSQL 18, Glossary, Constraint) |
| `PrimaryKey` | « A special case of a unique constraint defined on a table or other relation that also guarantees that all of the attributes within the primary key do not have null values » | (PostgreSQL 18, Glossary, Primary key) |
| `ForeignKey` | Contrainte sur une ou plusieurs colonnes d’une table, dont les valeurs doivent désigner au plus une ligne d’une autre table, ou parfois de la même. | (PostgreSQL 18, Glossary, Foreign key) |
| `UniqueConstraint` | Contrainte qui n’autorise qu’une seule fois chaque valeur d’une colonne, ou chaque combinaison de valeurs de plusieurs colonnes. | (PostgreSQL 18, Glossary, Unique constraint) |
| `CheckConstraint` | Contrainte qui limite les valeurs permises dans une ou plusieurs colonnes, sans regarder les autres lignes. | (PostgreSQL 18, Glossary, Check constraint) |
| `CheckClause` | « The check expression of the check constraint ». Dans `CHECK (price > 0)`, c’est `price > 0`. | (PostgreSQL 18, Information Schema, check_constraints ; vue de l’ISO/IEC 9075-11, CHECK_CONSTRAINTS.CHECK_CLAUSE) |
| `DeleteRule` | Règle de suppression de la clé étrangère : `CASCADE`, `SET NULL`, `SET DEFAULT`, `RESTRICT` ou `NO ACTION`. | (PostgreSQL 18, Information Schema, referential_constraints ; vue de l’ISO/IEC 9075-11, REFERENTIAL_CONSTRAINTS.DELETE_RULE) |
| `UpdateRule` | Règle de modification de la clé étrangère : `CASCADE`, `SET NULL`, `SET DEFAULT`, `RESTRICT` ou `NO ACTION`. | (PostgreSQL 18, Information Schema, referential_constraints ; vue de l’ISO/IEC 9075-11, REFERENTIAL_CONSTRAINTS.UPDATE_RULE) |

[Retour au vocabulaire](../index.md)
