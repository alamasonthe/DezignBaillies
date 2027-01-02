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
| `ConnectionSettings` | Réglages qui servent à ouvrir la `Connection` : le module à utiliser, et un texte que seul ce module sait lire (serveur, fichier, utilisateur…). | |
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
| `Constraint` | Règle que les données d’une table doivent respecter : unicité, référence ou condition. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `PrimaryKey` | La contrainte d’unicité déclarée `PRIMARY KEY`. Aucune de ses colonnes ne peut être vide. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `ForeignKey` | Relie des colonnes d’une table aux colonnes d’une contrainte d’unicité de la table visée. | (ISO/IEC 9075-2:1999, 4.17.2, referential constraint) |
| `UniqueConstraint` | Deux lignes ne peuvent pas avoir les mêmes valeurs dans ces colonnes. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `CheckConstraint` | Sa condition ne doit être fausse pour aucune ligne. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `CheckClause` | La condition d’une `CheckConstraint` ; dans `CHECK (price > 0)`, c’est `price > 0`. | (ISO/IEC 9075-11, CHECK_CONSTRAINTS.CHECK_CLAUSE) |
| `ReferencingColumn` | La colonne qui porte la `ForeignKey`, par exemple `orders.product_no`. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `ReferencedTable` | La table visée par la `ForeignKey`, par exemple `products`. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `ReferencedColumn` | La colonne visée par la `ForeignKey`, par exemple `products.product_no`. | (ISO/IEC 9075-2:1999, 4.17.2) |
| `DeleteRule` | Ce que fait la base quand la ligne visée est supprimée : `CASCADE`, `SET NULL`, `SET DEFAULT`, `RESTRICT` ou `NO ACTION`. | (ISO/IEC 9075-2:1999, 11.8 ; ISO/IEC 9075-11, REFERENTIAL_CONSTRAINTS.DELETE_RULE) |
| `UpdateRule` | La même chose quand la valeur visée change. | (ISO/IEC 9075-2:1999, 11.8 ; ISO/IEC 9075-11, REFERENTIAL_CONSTRAINTS.UPDATE_RULE) |

## Index

| Terme | Définition | Source |
| --- | --- | --- |
| `Index` | Liste de pointeurs vers les lignes d’une table, triée selon les valeurs d’une ou de plusieurs colonnes. | (X/Open C449, 2.3.3) |
| `IndexColumn` | Une des colonnes dont les valeurs donnent l’ordre de l’index. | (X/Open C449, 2.3.3) |
| `IsUnique` | L’index empêche deux lignes d’avoir les mêmes valeurs dans ses colonnes. | (X/Open C449, 2.3.5) |
| `IsFiltered` | L’index ne contient qu’une partie des lignes. | (M. Stonebraker, The Case for Partial Indexes, SIGMOD Record, 1989) |
| `FilterCondition` | La condition qui choisit les lignes d’un index filtré, par exemple `IsDeleted = 0`. | |
| `IndexDefinition` | Le texte SQL complet qui crée l’index. Dans la classe : `Index.Definition`. | (CREATE INDEX, X/Open C449, 5.3.5) |
| `IsDescending` | La colonne est triée de la plus grande valeur à la plus petite. | (mot-clé DESC de la norme SQL) |

## Trigger

| Terme | Définition | Source |
| --- | --- | --- |
| `Trigger` | Action attachée à une table, que la base lance elle-même quand un évènement s’y produit. | (ISO/IEC 9075-2:1999, 4.35) |
| `TriggerActionTiming` | Le moment où le trigger se lance : `BEFORE`, `AFTER` ou `INSTEAD OF`. Dans la classe : `Trigger.ActionTiming`. | (ISO/IEC 9075-2:1999, 4.35 ; ISO/IEC 9075-11, TRIGGERS.ACTION_TIMING) |
| `TriggerEvent` | L’évènement qui lance le trigger : `INSERT`, `UPDATE` ou `DELETE`. Dans la classe : `Trigger.Events`. | (ISO/IEC 9075-2:1999, 4.35 ; ISO/IEC 9075-11, TRIGGERS.EVENT_MANIPULATION) |
| `IsEnabled` | Le trigger est actif. | |
| `TriggerDefinition` | Texte SQL qui définit le trigger. Dans la classe : `Trigger.Definition`. | |

## Vue et routine

| Terme | Définition | Source |
| --- | --- | --- |
| `View` | Requête enregistrée sous un nom. | (ISO/IEC 9075-1:1999, 4.3) |
| `ViewDefinition` | Le texte SQL qui définit la vue. Dans la classe : `View.Definition`. | (ISO/IEC 9075-11, VIEWS.VIEW_DEFINITION) |
| `Routine` | Parent de `Function` et de `Procedure`. | (ISO/IEC 9075-2:1999, 4.23) |
| `RoutineType` | Type d’une routine : `Function` ou `Procedure`. | |
| `Function` | Routine qui renvoie une valeur quand on l’appelle. | (ISO/IEC 9075-2:1999, 4.23) |
| `Procedure` | Routine que l’on lance avec l’instruction `CALL`. | (ISO/IEC 9075-2:1999, 4.23) |
| `RoutineDefinition` | Le texte SQL qui définit la routine. Dans la classe : `Definition`. | (ISO/IEC 9075-11, ROUTINES.ROUTINE_DEFINITION) |
| `RoutineParameter` | Une valeur d’entrée ou de sortie d’une routine : un type, une position, et souvent un nom. | (ISO/IEC 9075-2:1999, 4.23) |
| `RoutineParameterMode` | Le sens du paramètre : `IN`, `OUT` ou `INOUT`. Dans la classe : `RoutineParameter.Mode`. | (ISO/IEC 9075-2:1999, 11.49 ; ISO/IEC 9075-11, PARAMETERS.PARAMETER_MODE) |
| `DependentObject` | Un objet qui en utilise un autre. | |
| `TableUsage` | Une table utilisée par une vue ou par une routine. | (ISO/IEC 9075-11, VIEW_TABLE_USAGE, ROUTINE_TABLE_USAGE) |
| `ColumnUsage` | Une colonne utilisée par une vue ou par une routine. | (ISO/IEC 9075-11, VIEW_COLUMN_USAGE, ROUTINE_COLUMN_USAGE) |
| `RoutineUsage` | Une routine utilisée par une vue ou par une routine. | (ISO/IEC 9075-11, VIEW_ROUTINE_USAGE, ROUTINE_ROUTINE_USAGE) |
| `ResultSet` | Les lignes renvoyées par une requête ; la norme réserve le mot aux lignes qu’une procédure renvoie. | (ISO/IEC 9075-2:1999, 4.29) |

[Retour au vocabulaire](../index.md)
