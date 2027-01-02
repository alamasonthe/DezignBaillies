# Vues `INFORMATION_SCHEMA` : extrait de la documentation de PostgreSQL 18

Copie de référence pour le vocabulaire métier. Voir [Vocabulaire de Dézign’Baillies](../index.md).

- **Ce texte n’est pas la norme ISO.** C’est la description, par PostgreSQL, de vues que la norme ISO/IEC 9075 définit dans sa partie 11.
- **Les remarques qui nomment PostgreSQL ne font pas partie de la norme.** Elles disent ce que PostgreSQL fait ou ne fait pas.
- Les phrases anglaises sont celles de la source, inchangées. Seule la mise en forme est convertie en Markdown.
- Source : <https://raw.githubusercontent.com/postgres/postgres/REL_18_STABLE/doc/src/sgml/information_schema.sgml>
- Branche `REL_18_STABLE`, commit `2e2730908632`, téléchargée le 2027-01-02.
- Trois vues de la norme n’existent pas dans PostgreSQL et manquent donc ici : `TRIGGER_TABLE_USAGE`, `TRIGGER_COLUMN_USAGE`, `TRIGGER_ROUTINE_USAGE`.

## Licence de la source

```text
PostgreSQL Database Management System
(also known as Postgres, formerly known as Postgres95)

Portions Copyright (c) 1996-2026, PostgreSQL Global Development Group

Portions Copyright (c) 1994, The Regents of the University of California

Permission to use, copy, modify, and distribute this software and its
documentation for any purpose, without fee, and without a written agreement
is hereby granted, provided that the above copyright notice and this
paragraph and the following two paragraphs appear in all copies.

IN NO EVENT SHALL THE UNIVERSITY OF CALIFORNIA BE LIABLE TO ANY PARTY FOR
DIRECT, INDIRECT, SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES, INCLUDING
LOST PROFITS, ARISING OUT OF THE USE OF THIS SOFTWARE AND ITS
DOCUMENTATION, EVEN IF THE UNIVERSITY OF CALIFORNIA HAS BEEN ADVISED OF THE
POSSIBILITY OF SUCH DAMAGE.

THE UNIVERSITY OF CALIFORNIA SPECIFICALLY DISCLAIMS ANY WARRANTIES,
INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY
AND FITNESS FOR A PARTICULAR PURPOSE.  THE SOFTWARE PROVIDED HEREUNDER IS
ON AN "AS IS" BASIS, AND THE UNIVERSITY OF CALIFORNIA HAS NO OBLIGATIONS TO
PROVIDE MAINTENANCE, SUPPORT, UPDATES, ENHANCEMENTS, OR MODIFICATIONS.
```

## The Information Schema

The information schema consists of a set of views that contain information about the objects defined in the current database. The information schema is defined in the SQL standard and can therefore be expected to be portable and remain stable — unlike the system catalogs, which are specific to PostgreSQL and are modeled after implementation concerns. The information schema views do not, however, contain information about PostgreSQL-specific features; to inquire about those you need to query the system catalogs or other PostgreSQL-specific views.

> **Note:** When querying the database for constraint information, it is possible for a standard-compliant query that expects to return one row to return several. This is because the SQL standard requires constraint names to be unique within a schema, but PostgreSQL does not enforce this restriction. PostgreSQL automatically-generated constraint names avoid duplicates in the same schema, but users can specify such duplicate names.
>
> **Note:** This problem can appear when querying information schema views such as `check_constraint_routine_usage`, `check_constraints`, `domain_constraints`, and `referential_constraints`. Some other views have similar issues but contain the table name to help distinguish duplicate rows, e.g., `constraint_column_usage`, `constraint_table_usage`, `table_constraints`.

## `information_schema_catalog_name`

`information_schema_catalog_name` is a table that always contains one row and one column containing the name of the current database (current catalog, in SQL terminology).

| Column | Type | Description |
| --- | --- | --- |
| `catalog_name` | `sql_identifier` | Name of the database that contains this information schema |

## `schemata`

The view `schemata` contains all schemas in the current database that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `catalog_name` | `sql_identifier` | Name of the database that the schema is contained in (always the current database) |
| `schema_name` | `sql_identifier` | Name of the schema |
| `schema_owner` | `sql_identifier` | Name of the owner of the schema |
| `default_character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `default_character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `default_character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `sql_path` | `character_data` | Applies to a feature not available in PostgreSQL |

## `tables`

The view `tables` contains all tables and views defined in the current database. Only those tables and views are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table |
| `table_name` | `sql_identifier` | Name of the table |
| `table_type` | `character_data` | Type of the table: `BASE TABLE` for a persistent base table (the normal table type), `VIEW` for a view, `FOREIGN` for a foreign table, or `LOCAL TEMPORARY` for a temporary table |
| `self_referencing_column_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `reference_generation` | `character_data` | Applies to a feature not available in PostgreSQL |
| `user_defined_type_catalog` | `sql_identifier` | If the table is a typed table, the name of the database that contains the underlying data type (always the current database), else null. |
| `user_defined_type_schema` | `sql_identifier` | If the table is a typed table, the name of the schema that contains the underlying data type, else null. |
| `user_defined_type_name` | `sql_identifier` | If the table is a typed table, the name of the underlying data type, else null. |
| `is_insertable_into` | `yes_or_no` | `YES` if the table is insertable into, `NO` if not (Base tables are always insertable into, views not necessarily.) |
| `is_typed` | `yes_or_no` | `YES` if the table is a typed table, `NO` if not |
| `commit_action` | `character_data` | Not yet implemented |

## `columns`

The view `columns` contains information about all table columns (or view columns) in the database. System columns (`ctid`, etc.) are not included. Only those columns are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database containing the table (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema containing the table |
| `table_name` | `sql_identifier` | Name of the table |
| `column_name` | `sql_identifier` | Name of the column |
| `ordinal_position` | `cardinal_number` | Ordinal position of the column within the table (count starts at 1) |
| `column_default` | `character_data` | Default expression of the column |
| `is_nullable` | `yes_or_no` | `YES` if the column is possibly nullable, `NO` if it is known not nullable. A not-null constraint is one way a column can be known not nullable, but there can be others. |
| `data_type` | `character_data` | Data type of the column, if it is a built-in type, or `ARRAY` if it is some array (in that case, see the view `element_types`), else `USER-DEFINED` (in that case, the type is identified in `udt_name` and associated columns). If the column is based on a domain, this column refers to the type underlying the domain (and the domain is identified in `domain_name` and associated columns). |
| `character_maximum_length` | `cardinal_number` | If `data_type` identifies a character or bit string type, the declared maximum length; null for all other data types or if no maximum length was declared. |
| `character_octet_length` | `cardinal_number` | If `data_type` identifies a character type, the maximum possible length in octets (bytes) of a datum; null for all other data types. The maximum octet length depends on the declared character maximum length (see above) and the server encoding. |
| `numeric_precision` | `cardinal_number` | If `data_type` identifies a numeric type, this column contains the (declared or implicit) precision of the type for this column. The precision indicates the number of significant digits. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. For all other data types, this column is null. |
| `numeric_precision_radix` | `cardinal_number` | If `data_type` identifies a numeric type, this column indicates in which base the values in the columns `numeric_precision` and `numeric_scale` are expressed. The value is either 2 or 10. For all other data types, this column is null. |
| `numeric_scale` | `cardinal_number` | If `data_type` identifies an exact numeric type, this column contains the (declared or implicit) scale of the type for this column. The scale indicates the number of significant digits to the right of the decimal point. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. For all other data types, this column is null. |
| `datetime_precision` | `cardinal_number` | If `data_type` identifies a date, time, timestamp, or interval type, this column contains the (declared or implicit) fractional seconds precision of the type for this column, that is, the number of decimal digits maintained following the decimal point in the seconds value. For all other data types, this column is null. |
| `interval_type` | `character_data` | If `data_type` identifies an interval type, this column contains the specification which fields the intervals include for this column, e.g., `YEAR TO MONTH`, `DAY TO SECOND`, etc. If no field restrictions were specified (that is, the interval accepts all fields), and for all other data types, this field is null. |
| `interval_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL (see `datetime_precision` for the fractional seconds precision of interval type columns) |
| `character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_catalog` | `sql_identifier` | Name of the database containing the collation of the column (always the current database), null if default or the data type of the column is not collatable |
| `collation_schema` | `sql_identifier` | Name of the schema containing the collation of the column, null if default or the data type of the column is not collatable |
| `collation_name` | `sql_identifier` | Name of the collation of the column, null if default or the data type of the column is not collatable |
| `domain_catalog` | `sql_identifier` | If the column has a domain type, the name of the database that the domain is defined in (always the current database), else null. |
| `domain_schema` | `sql_identifier` | If the column has a domain type, the name of the schema that the domain is defined in, else null. |
| `domain_name` | `sql_identifier` | If the column has a domain type, the name of the domain, else null. |
| `udt_catalog` | `sql_identifier` | Name of the database that the column data type (the underlying type of the domain, if applicable) is defined in (always the current database) |
| `udt_schema` | `sql_identifier` | Name of the schema that the column data type (the underlying type of the domain, if applicable) is defined in |
| `udt_name` | `sql_identifier` | Name of the column data type (the underlying type of the domain, if applicable) |
| `scope_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `maximum_cardinality` | `cardinal_number` | Always null, because arrays always have unlimited maximum cardinality in PostgreSQL |
| `dtd_identifier` | `sql_identifier` | An identifier of the data type descriptor of the column, unique among the data type descriptors pertaining to the table. This is mainly useful for joining with other instances of such identifiers. (The specific format of the identifier is not defined and not guaranteed to remain the same in future versions.) |
| `is_self_referencing` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `is_identity` | `yes_or_no` | If the column is an identity column, then `YES`, else `NO`. |
| `identity_generation` | `character_data` | If the column is an identity column, then `ALWAYS` or `BY DEFAULT`, reflecting the definition of the column. |
| `identity_start` | `character_data` | If the column is an identity column, then the start value of the internal sequence, else null. |
| `identity_increment` | `character_data` | If the column is an identity column, then the increment of the internal sequence, else null. |
| `identity_maximum` | `character_data` | If the column is an identity column, then the maximum value of the internal sequence, else null. |
| `identity_minimum` | `character_data` | If the column is an identity column, then the minimum value of the internal sequence, else null. |
| `identity_cycle` | `yes_or_no` | If the column is an identity column, then `YES` if the internal sequence cycles or `NO` if it does not; otherwise null. |
| `is_generated` | `character_data` | If the column is a generated column, then `ALWAYS`, else `NEVER`. |
| `generation_expression` | `character_data` | If the column is a generated column, then the generation expression, else null. |
| `is_updatable` | `yes_or_no` | `YES` if the column is updatable, `NO` if not (Columns in base tables are always updatable, columns in views not necessarily) |

Since data types can be defined in a variety of ways in SQL, and PostgreSQL contains additional ways to define data types, their representation in the information schema can be somewhat difficult. The column `data_type` is supposed to identify the underlying built-in type of the column. In PostgreSQL, this means that the type is defined in the system catalog schema `pg_catalog`. This column might be useful if the application can handle the well-known built-in types specially (for example, format the numeric types differently or use the data in the precision columns). The columns `udt_name`, `udt_schema`, and `udt_catalog` always identify the underlying data type of the column, even if the column is based on a domain. (Since PostgreSQL treats built-in types like user-defined types, built-in types appear here as well. This is an extension of the SQL standard.) These columns should be used if an application wants to process data differently according to the type, because in that case it wouldn't matter if the column is really based on a domain. If the column is based on a domain, the identity of the domain is stored in the columns `domain_name`, `domain_schema`, and `domain_catalog`. If you want to pair up columns with their associated data types and treat domains as separate types, you could write `coalesce(domain_name, udt_name)`, etc.

## `views`

The view `views` contains all views defined in the current database. Only those views are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database that contains the view (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the view |
| `table_name` | `sql_identifier` | Name of the view |
| `view_definition` | `character_data` | Query expression defining the view (null if the view is not owned by a currently enabled role) |
| `check_option` | `character_data` | `CASCADED` or `LOCAL` if the view has a `CHECK OPTION` defined on it, `NONE` if not |
| `is_updatable` | `yes_or_no` | `YES` if the view is updatable (allows `UPDATE` and `DELETE`), `NO` if not |
| `is_insertable_into` | `yes_or_no` | `YES` if the view is insertable into (allows `INSERT`), `NO` if not |
| `is_trigger_updatable` | `yes_or_no` | `YES` if the view has an `INSTEAD OF` `UPDATE` trigger defined on it, `NO` if not |
| `is_trigger_deletable` | `yes_or_no` | `YES` if the view has an `INSTEAD OF` `DELETE` trigger defined on it, `NO` if not |
| `is_trigger_insertable_into` | `yes_or_no` | `YES` if the view has an `INSTEAD OF` `INSERT` trigger defined on it, `NO` if not |

## `table_constraints`

The view `table_constraints` contains all constraints belonging to tables that the current user owns or has some privilege other than `SELECT` on.

| Column | Type | Description |
| --- | --- | --- |
| `constraint_catalog` | `sql_identifier` | Name of the database that contains the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema that contains the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table |
| `table_name` | `sql_identifier` | Name of the table |
| `constraint_type` | `character_data` | Type of the constraint: `CHECK` (includes not-null constraints), `FOREIGN KEY`, `PRIMARY KEY`, or `UNIQUE` |
| `is_deferrable` | `yes_or_no` | `YES` if the constraint is deferrable, `NO` if not |
| `initially_deferred` | `yes_or_no` | `YES` if the constraint is deferrable and initially deferred, `NO` if not |
| `enforced` | `yes_or_no` | `YES` if the constraint is enforced, `NO` if not |
| `nulls_distinct` | `yes_or_no` | If the constraint is a unique constraint, then `YES` if the constraint treats nulls as distinct or `NO` if it treats nulls as not distinct, otherwise null for other types of constraints. |

## `check_constraints`

The view `check_constraints` contains all check constraints, either defined on a table or on a domain, that are owned by a currently enabled role. (The owner of the table or domain is the owner of the constraint.)

The SQL standard considers not-null constraints to be check constraints with a `CHECK (column_name IS NOT NULL)` expression. So not-null constraints are also included here and don't have a separate view.

| Column | Type | Description |
| --- | --- | --- |
| `constraint_catalog` | `sql_identifier` | Name of the database containing the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema containing the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |
| `check_clause` | `character_data` | The check expression of the check constraint |

## `key_column_usage`

The view `key_column_usage` identifies all columns in the current database that are restricted by some unique, primary key, or foreign key constraint. Check constraints are not included in this view. Only those columns are shown that the current user has access to, by way of being the owner or having some privilege.

| Column | Type | Description |
| --- | --- | --- |
| `constraint_catalog` | `sql_identifier` | Name of the database that contains the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema that contains the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that contains the column that is restricted by this constraint (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that contains the column that is restricted by this constraint |
| `table_name` | `sql_identifier` | Name of the table that contains the column that is restricted by this constraint |
| `column_name` | `sql_identifier` | Name of the column that is restricted by this constraint |
| `ordinal_position` | `cardinal_number` | Ordinal position of the column within the constraint key (count starts at 1) |
| `position_in_unique_constraint` | `cardinal_number` | For a foreign-key constraint, ordinal position of the referenced column within its unique constraint (count starts at 1); otherwise null |

## `constraint_column_usage`

The view `constraint_column_usage` identifies all columns in the current database that are used by some constraint. Only those columns are shown that are contained in a table owned by a currently enabled role. For a check constraint, this view identifies the columns that are used in the check expression. For a not-null constraint, this view identifies the column that the constraint is defined on. For a foreign key constraint, this view identifies the columns that the foreign key references. For a unique or primary key constraint, this view identifies the constrained columns.

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that contains the column that is used by some constraint (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that contains the column that is used by some constraint |
| `table_name` | `sql_identifier` | Name of the table that contains the column that is used by some constraint |
| `column_name` | `sql_identifier` | Name of the column that is used by some constraint |
| `constraint_catalog` | `sql_identifier` | Name of the database that contains the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema that contains the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |

## `constraint_table_usage`

The view `constraint_table_usage` identifies all tables in the current database that are used by some constraint and are owned by a currently enabled role. (This is different from the view `table_constraints`, which identifies all table constraints along with the table they are defined on.) For a foreign key constraint, this view identifies the table that the foreign key references. For a unique or primary key constraint, this view simply identifies the table the constraint belongs to. Check constraints and not-null constraints are not included in this view.

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that is used by some constraint (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that is used by some constraint |
| `table_name` | `sql_identifier` | Name of the table that is used by some constraint |
| `constraint_catalog` | `sql_identifier` | Name of the database that contains the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema that contains the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |

## `referential_constraints`

The view `referential_constraints` contains all referential (foreign key) constraints in the current database. Only those constraints are shown for which the current user has write access to the referencing table (by way of being the owner or having some privilege other than `SELECT`).

| Column | Type | Description |
| --- | --- | --- |
| `constraint_catalog` | `sql_identifier` | Name of the database containing the constraint (always the current database) |
| `constraint_schema` | `sql_identifier` | Name of the schema containing the constraint |
| `constraint_name` | `sql_identifier` | Name of the constraint |
| `unique_constraint_catalog` | `sql_identifier` | Name of the database that contains the unique or primary key constraint that the foreign key constraint references (always the current database) |
| `unique_constraint_schema` | `sql_identifier` | Name of the schema that contains the unique or primary key constraint that the foreign key constraint references |
| `unique_constraint_name` | `sql_identifier` | Name of the unique or primary key constraint that the foreign key constraint references |
| `match_option` | `character_data` | Match option of the foreign key constraint: `FULL`, `PARTIAL`, or `NONE`. |
| `update_rule` | `character_data` | Update rule of the foreign key constraint: `CASCADE`, `SET NULL`, `SET DEFAULT`, `RESTRICT`, or `NO ACTION`. |
| `delete_rule` | `character_data` | Delete rule of the foreign key constraint: `CASCADE`, `SET NULL`, `SET DEFAULT`, `RESTRICT`, or `NO ACTION`. |

## `triggers`

The view `triggers` contains all triggers defined in the current database on tables and views that the current user owns or has some privilege other than `SELECT` on.

| Column | Type | Description |
| --- | --- | --- |
| `trigger_catalog` | `sql_identifier` | Name of the database that contains the trigger (always the current database) |
| `trigger_schema` | `sql_identifier` | Name of the schema that contains the trigger |
| `trigger_name` | `sql_identifier` | Name of the trigger |
| `event_manipulation` | `character_data` | Event that fires the trigger (`INSERT`, `UPDATE`, or `DELETE`) |
| `event_object_catalog` | `sql_identifier` | Name of the database that contains the table that the trigger is defined on (always the current database) |
| `event_object_schema` | `sql_identifier` | Name of the schema that contains the table that the trigger is defined on |
| `event_object_table` | `sql_identifier` | Name of the table that the trigger is defined on |
| `action_order` | `cardinal_number` | Firing order among triggers on the same table having the same `event_manipulation`, `action_timing`, and `action_orientation`. In PostgreSQL, triggers are fired in name order, so this column reflects that. |
| `action_condition` | `character_data` | `WHEN` condition of the trigger, null if none (also null if the table is not owned by a currently enabled role) |
| `action_statement` | `character_data` | Statement that is executed by the trigger (currently always `EXECUTE FUNCTION function(...)`) |
| `action_orientation` | `character_data` | Identifies whether the trigger fires once for each processed row or once for each statement (`ROW` or `STATEMENT`) |
| `action_timing` | `character_data` | Time at which the trigger fires (`BEFORE`, `AFTER`, or `INSTEAD OF`) |
| `action_reference_old_table` | `sql_identifier` | Name of the “old” transition table, or null if none |
| `action_reference_new_table` | `sql_identifier` | Name of the “new” transition table, or null if none |
| `action_reference_old_row` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `action_reference_new_row` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `created` | `time_stamp` | Applies to a feature not available in PostgreSQL |

Triggers in PostgreSQL have two incompatibilities with the SQL standard that affect the representation in the information schema. First, trigger names are local to each table in PostgreSQL, rather than being independent schema objects. Therefore there can be duplicate trigger names defined in one schema, so long as they belong to different tables. (`trigger_catalog` and `trigger_schema` are really the values pertaining to the table that the trigger is defined on.) Second, triggers can be defined to fire on multiple events in PostgreSQL (e.g., `ON INSERT OR UPDATE`), whereas the SQL standard only allows one. If a trigger is defined to fire on multiple events, it is represented as multiple rows in the information schema, one for each type of event. As a consequence of these two issues, the primary key of the view `triggers` is really `(trigger_catalog, trigger_schema, event_object_table, trigger_name, event_manipulation)` instead of `(trigger_catalog, trigger_schema, trigger_name)`, which is what the SQL standard specifies. Nonetheless, if you define your triggers in a manner that conforms with the SQL standard (trigger names unique in the schema and only one event type per trigger), this will not affect you.

> **Note:** Prior to PostgreSQL 9.1, this view's columns `action_timing`, `action_reference_old_table`, `action_reference_new_table`, `action_reference_old_row`, and `action_reference_new_row` were named `condition_timing`, `condition_reference_old_table`, `condition_reference_new_table`, `condition_reference_old_row`, and `condition_reference_new_row` respectively. That was how they were named in the SQL:1999 standard. The new naming conforms to SQL:2003 and later.

## `triggered_update_columns`

For triggers in the current database that specify a column list (like `UPDATE OF column1, column2`), the view `triggered_update_columns` identifies these columns. Triggers that do not specify a column list are not included in this view. Only those columns are shown that the current user owns or has some privilege other than `SELECT` on.

| Column | Type | Description |
| --- | --- | --- |
| `trigger_catalog` | `sql_identifier` | Name of the database that contains the trigger (always the current database) |
| `trigger_schema` | `sql_identifier` | Name of the schema that contains the trigger |
| `trigger_name` | `sql_identifier` | Name of the trigger |
| `event_object_catalog` | `sql_identifier` | Name of the database that contains the table that the trigger is defined on (always the current database) |
| `event_object_schema` | `sql_identifier` | Name of the schema that contains the table that the trigger is defined on |
| `event_object_table` | `sql_identifier` | Name of the table that the trigger is defined on |
| `event_object_column` | `sql_identifier` | Name of the column that the trigger is defined on |

## `routines`

The view `routines` contains all functions and procedures in the current database. Only those functions and procedures are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `specific_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the function |
| `specific_name` | `sql_identifier` | The “specific name” of the function. This is a name that uniquely identifies the function in the schema, even if the real name of the function is overloaded. The format of the specific name is not defined, it should only be used to compare it to other instances of specific routine names. |
| `routine_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `routine_schema` | `sql_identifier` | Name of the schema containing the function |
| `routine_name` | `sql_identifier` | Name of the function (might be duplicated in case of overloading) |
| `routine_type` | `character_data` | `FUNCTION` for a function, `PROCEDURE` for a procedure |
| `module_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `module_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `module_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `udt_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `udt_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `udt_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `data_type` | `character_data` | Return data type of the function, if it is a built-in type, or `ARRAY` if it is some array (in that case, see the view `element_types`), else `USER-DEFINED` (in that case, the type is identified in `type_udt_name` and associated columns). Null for a procedure. |
| `character_maximum_length` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `character_octet_length` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_catalog` | `sql_identifier` | Always null, since this information is not applied to return data types in PostgreSQL |
| `collation_schema` | `sql_identifier` | Always null, since this information is not applied to return data types in PostgreSQL |
| `collation_name` | `sql_identifier` | Always null, since this information is not applied to return data types in PostgreSQL |
| `numeric_precision` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `numeric_precision_radix` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `numeric_scale` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `datetime_precision` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `interval_type` | `character_data` | Always null, since this information is not applied to return data types in PostgreSQL |
| `interval_precision` | `cardinal_number` | Always null, since this information is not applied to return data types in PostgreSQL |
| `type_udt_catalog` | `sql_identifier` | Name of the database that the return data type of the function is defined in (always the current database). Null for a procedure. |
| `type_udt_schema` | `sql_identifier` | Name of the schema that the return data type of the function is defined in. Null for a procedure. |
| `type_udt_name` | `sql_identifier` | Name of the return data type of the function. Null for a procedure. |
| `scope_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `maximum_cardinality` | `cardinal_number` | Always null, because arrays always have unlimited maximum cardinality in PostgreSQL |
| `dtd_identifier` | `sql_identifier` | An identifier of the data type descriptor of the return data type of this function, unique among the data type descriptors pertaining to the function. This is mainly useful for joining with other instances of such identifiers. (The specific format of the identifier is not defined and not guaranteed to remain the same in future versions.) |
| `routine_body` | `character_data` | If the function is an SQL function, then `SQL`, else `EXTERNAL`. |
| `routine_definition` | `character_data` | The source text of the function (null if the function is not owned by a currently enabled role). (According to the SQL standard, this column is only applicable if `routine_body` is `SQL`, but in PostgreSQL it will contain whatever source text was specified when the function was created.) |
| `external_name` | `character_data` | If this function is a C function, then the external name (link symbol) of the function; else null. (This works out to be the same value that is shown in `routine_definition`.) |
| `external_language` | `character_data` | The language the function is written in |
| `parameter_style` | `character_data` | Always `GENERAL` (The SQL standard defines other parameter styles, which are not available in PostgreSQL.) |
| `is_deterministic` | `yes_or_no` | If the function is declared immutable (called deterministic in the SQL standard), then `YES`, else `NO`. (You cannot query the other volatility levels available in PostgreSQL through the information schema.) |
| `sql_data_access` | `character_data` | Always `MODIFIES`, meaning that the function possibly modifies SQL data. This information is not useful for PostgreSQL. |
| `is_null_call` | `yes_or_no` | If the function automatically returns null if any of its arguments are null, then `YES`, else `NO`. Null for a procedure. |
| `sql_path` | `character_data` | Applies to a feature not available in PostgreSQL |
| `schema_level_routine` | `yes_or_no` | Always `YES` (The opposite would be a method of a user-defined type, which is a feature not available in PostgreSQL.) |
| `max_dynamic_result_sets` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `is_user_defined_cast` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `is_implicitly_invocable` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `security_type` | `character_data` | If the function runs with the privileges of the current user, then `INVOKER`, if the function runs with the privileges of the user who defined it, then `DEFINER`. |
| `to_sql_specific_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `to_sql_specific_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `to_sql_specific_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `as_locator` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `created` | `time_stamp` | Applies to a feature not available in PostgreSQL |
| `last_altered` | `time_stamp` | Applies to a feature not available in PostgreSQL |
| `new_savepoint_level` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `is_udt_dependent` | `yes_or_no` | Currently always `NO`. The alternative `YES` applies to a feature not available in PostgreSQL. |
| `result_cast_from_data_type` | `character_data` | Applies to a feature not available in PostgreSQL |
| `result_cast_as_locator` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `result_cast_char_max_length` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_char_octet_length` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_char_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_char_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_char_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_collation_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_collation_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_collation_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_numeric_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_numeric_precision_radix` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_numeric_scale` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_datetime_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_interval_type` | `character_data` | Applies to a feature not available in PostgreSQL |
| `result_cast_interval_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_type_udt_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_type_udt_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_type_udt_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_scope_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_scope_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_scope_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `result_cast_maximum_cardinality` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `result_cast_dtd_identifier` | `sql_identifier` | Applies to a feature not available in PostgreSQL |

## `parameters`

The view `parameters` contains information about the parameters (arguments) of all functions in the current database. Only those functions are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `specific_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the function |
| `specific_name` | `sql_identifier` | The “specific name” of the function. See `infoschema-routines` for more information. |
| `ordinal_position` | `cardinal_number` | Ordinal position of the parameter in the argument list of the function (count starts at 1) |
| `parameter_mode` | `character_data` | `IN` for input parameter, `OUT` for output parameter, and `INOUT` for input/output parameter. |
| `is_result` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `as_locator` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `parameter_name` | `sql_identifier` | Name of the parameter, or null if the parameter has no name |
| `data_type` | `character_data` | Data type of the parameter, if it is a built-in type, or `ARRAY` if it is some array (in that case, see the view `element_types`), else `USER-DEFINED` (in that case, the type is identified in `udt_name` and associated columns). |
| `character_maximum_length` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `character_octet_length` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_catalog` | `sql_identifier` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `collation_schema` | `sql_identifier` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `collation_name` | `sql_identifier` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `numeric_precision` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `numeric_precision_radix` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `numeric_scale` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `datetime_precision` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `interval_type` | `character_data` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `interval_precision` | `cardinal_number` | Always null, since this information is not applied to parameter data types in PostgreSQL |
| `udt_catalog` | `sql_identifier` | Name of the database that the data type of the parameter is defined in (always the current database) |
| `udt_schema` | `sql_identifier` | Name of the schema that the data type of the parameter is defined in |
| `udt_name` | `sql_identifier` | Name of the data type of the parameter |
| `scope_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `maximum_cardinality` | `cardinal_number` | Always null, because arrays always have unlimited maximum cardinality in PostgreSQL |
| `dtd_identifier` | `sql_identifier` | An identifier of the data type descriptor of the parameter, unique among the data type descriptors pertaining to the function. This is mainly useful for joining with other instances of such identifiers. (The specific format of the identifier is not defined and not guaranteed to remain the same in future versions.) |
| `parameter_default` | `character_data` | The default expression of the parameter, or null if none or if the function is not owned by a currently enabled role. |

## `routine_table_usage`

The view `routine_table_usage` is meant to identify all tables that are used by a function or procedure. This information is currently not tracked by PostgreSQL.

| Column | Type | Description |
| --- | --- | --- |
| `specific_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the function |
| `specific_name` | `sql_identifier` | The “specific name” of the function. See `infoschema-routines` for more information. |
| `routine_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `routine_schema` | `sql_identifier` | Name of the schema containing the function |
| `routine_name` | `sql_identifier` | Name of the function (might be duplicated in case of overloading) |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that is used by the function (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that is used by the function |
| `table_name` | `sql_identifier` | Name of the table that is used by the function |

## `routine_column_usage`

The view `routine_column_usage` identifies all columns that are used by a function or procedure, either in the SQL body or in parameter default expressions. (This only works for unquoted SQL bodies, not quoted bodies or functions in other languages.) A column is only included if its table is owned by a currently enabled role.

| Column | Type | Description |
| --- | --- | --- |
| `specific_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the function |
| `specific_name` | `sql_identifier` | The “specific name” of the function. See `infoschema-routines` for more information. |
| `routine_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `routine_schema` | `sql_identifier` | Name of the schema containing the function |
| `routine_name` | `sql_identifier` | Name of the function (might be duplicated in case of overloading) |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that is used by the function (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that is used by the function |
| `table_name` | `sql_identifier` | Name of the table that is used by the function |
| `column_name` | `sql_identifier` | Name of the column that is used by the function |

## `routine_routine_usage`

The view `routine_routine_usage` identifies all functions or procedures that are used by another (or the same) function or procedure, either in the SQL body or in parameter default expressions. (This only works for unquoted SQL bodies, not quoted bodies or functions in other languages.) An entry is included here only if the used function is owned by a currently enabled role. (There is no such restriction on the using function.)

Note that the entries for both functions in the view refer to the “specific” name of the routine, even though the column names are used in a way that is inconsistent with other information schema views about routines. This is per SQL standard, although it is arguably a misdesign. See `infoschema-routines` for more information about specific names.

| Column | Type | Description |
| --- | --- | --- |
| `specific_catalog` | `sql_identifier` | Name of the database containing the using function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the using function |
| `specific_name` | `sql_identifier` | The “specific name” of the using function. |
| `routine_catalog` | `sql_identifier` | Name of the database that contains the function that is used by the first function (always the current database) |
| `routine_schema` | `sql_identifier` | Name of the schema that contains the function that is used by the first function |
| `routine_name` | `sql_identifier` | The “specific name” of the function that is used by the first function. |

## `view_table_usage`

The view `view_table_usage` identifies all tables that are used in the query expression of a view (the `SELECT` statement that defines the view). A table is only included if that table is owned by a currently enabled role.

> **Note:** System tables are not included. This should be fixed sometime.

| Column | Type | Description |
| --- | --- | --- |
| `view_catalog` | `sql_identifier` | Name of the database that contains the view (always the current database) |
| `view_schema` | `sql_identifier` | Name of the schema that contains the view |
| `view_name` | `sql_identifier` | Name of the view |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that is used by the view (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that is used by the view |
| `table_name` | `sql_identifier` | Name of the table that is used by the view |

## `view_column_usage`

The view `view_column_usage` identifies all columns that are used in the query expression of a view (the `SELECT` statement that defines the view). A column is only included if the table that contains the column is owned by a currently enabled role.

> **Note:** Columns of system tables are not included. This should be fixed sometime.

| Column | Type | Description |
| --- | --- | --- |
| `view_catalog` | `sql_identifier` | Name of the database that contains the view (always the current database) |
| `view_schema` | `sql_identifier` | Name of the schema that contains the view |
| `view_name` | `sql_identifier` | Name of the view |
| `table_catalog` | `sql_identifier` | Name of the database that contains the table that contains the column that is used by the view (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema that contains the table that contains the column that is used by the view |
| `table_name` | `sql_identifier` | Name of the table that contains the column that is used by the view |
| `column_name` | `sql_identifier` | Name of the column that is used by the view |

## `view_routine_usage`

The view `view_routine_usage` identifies all routines (functions and procedures) that are used in the query expression of a view (the `SELECT` statement that defines the view). A routine is only included if that routine is owned by a currently enabled role.

| Column | Type | Description |
| --- | --- | --- |
| `table_catalog` | `sql_identifier` | Name of the database containing the view (always the current database) |
| `table_schema` | `sql_identifier` | Name of the schema containing the view |
| `table_name` | `sql_identifier` | Name of the view |
| `specific_catalog` | `sql_identifier` | Name of the database containing the function (always the current database) |
| `specific_schema` | `sql_identifier` | Name of the schema containing the function |
| `specific_name` | `sql_identifier` | The “specific name” of the function. See `infoschema-routines` for more information. |

## `sequences`

The view `sequences` contains all sequences defined in the current database. Only those sequences are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `sequence_catalog` | `sql_identifier` | Name of the database that contains the sequence (always the current database) |
| `sequence_schema` | `sql_identifier` | Name of the schema that contains the sequence |
| `sequence_name` | `sql_identifier` | Name of the sequence |
| `data_type` | `character_data` | The data type of the sequence. |
| `numeric_precision` | `cardinal_number` | This column contains the (declared or implicit) precision of the sequence data type (see above). The precision indicates the number of significant digits. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. |
| `numeric_precision_radix` | `cardinal_number` | This column indicates in which base the values in the columns `numeric_precision` and `numeric_scale` are expressed. The value is either 2 or 10. |
| `numeric_scale` | `cardinal_number` | This column contains the (declared or implicit) scale of the sequence data type (see above). The scale indicates the number of significant digits to the right of the decimal point. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. |
| `start_value` | `character_data` | The start value of the sequence |
| `minimum_value` | `character_data` | The minimum value of the sequence |
| `maximum_value` | `character_data` | The maximum value of the sequence |
| `increment` | `character_data` | The increment of the sequence |
| `cycle_option` | `yes_or_no` | `YES` if the sequence cycles, else `NO` |

Note that in accordance with the SQL standard, the start, minimum, maximum, and increment values are returned as character strings.

## `domains`

The view `domains` contains all domains defined in the current database. Only those domains are shown that the current user has access to (by way of being the owner or having some privilege).

| Column | Type | Description |
| --- | --- | --- |
| `domain_catalog` | `sql_identifier` | Name of the database that contains the domain (always the current database) |
| `domain_schema` | `sql_identifier` | Name of the schema that contains the domain |
| `domain_name` | `sql_identifier` | Name of the domain |
| `data_type` | `character_data` | Data type of the domain, if it is a built-in type, or `ARRAY` if it is some array (in that case, see the view `element_types`), else `USER-DEFINED` (in that case, the type is identified in `udt_name` and associated columns). |
| `character_maximum_length` | `cardinal_number` | If the domain has a character or bit string type, the declared maximum length; null for all other data types or if no maximum length was declared. |
| `character_octet_length` | `cardinal_number` | If the domain has a character type, the maximum possible length in octets (bytes) of a datum; null for all other data types. The maximum octet length depends on the declared character maximum length (see above) and the server encoding. |
| `character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_catalog` | `sql_identifier` | Name of the database containing the collation of the domain (always the current database), null if default or the data type of the domain is not collatable |
| `collation_schema` | `sql_identifier` | Name of the schema containing the collation of the domain, null if default or the data type of the domain is not collatable |
| `collation_name` | `sql_identifier` | Name of the collation of the domain, null if default or the data type of the domain is not collatable |
| `numeric_precision` | `cardinal_number` | If the domain has a numeric type, this column contains the (declared or implicit) precision of the type for this domain. The precision indicates the number of significant digits. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. For all other data types, this column is null. |
| `numeric_precision_radix` | `cardinal_number` | If the domain has a numeric type, this column indicates in which base the values in the columns `numeric_precision` and `numeric_scale` are expressed. The value is either 2 or 10. For all other data types, this column is null. |
| `numeric_scale` | `cardinal_number` | If the domain has an exact numeric type, this column contains the (declared or implicit) scale of the type for this domain. The scale indicates the number of significant digits to the right of the decimal point. It can be expressed in decimal (base 10) or binary (base 2) terms, as specified in the column `numeric_precision_radix`. For all other data types, this column is null. |
| `datetime_precision` | `cardinal_number` | If `data_type` identifies a date, time, timestamp, or interval type, this column contains the (declared or implicit) fractional seconds precision of the type for this domain, that is, the number of decimal digits maintained following the decimal point in the seconds value. For all other data types, this column is null. |
| `interval_type` | `character_data` | If `data_type` identifies an interval type, this column contains the specification which fields the intervals include for this domain, e.g., `YEAR TO MONTH`, `DAY TO SECOND`, etc. If no field restrictions were specified (that is, the interval accepts all fields), and for all other data types, this field is null. |
| `interval_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL (see `datetime_precision` for the fractional seconds precision of interval type domains) |
| `domain_default` | `character_data` | Default expression of the domain |
| `udt_catalog` | `sql_identifier` | Name of the database that the domain data type is defined in (always the current database) |
| `udt_schema` | `sql_identifier` | Name of the schema that the domain data type is defined in |
| `udt_name` | `sql_identifier` | Name of the domain data type |
| `scope_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `scope_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `maximum_cardinality` | `cardinal_number` | Always null, because arrays always have unlimited maximum cardinality in PostgreSQL |
| `dtd_identifier` | `sql_identifier` | An identifier of the data type descriptor of the domain, unique among the data type descriptors pertaining to the domain (which is trivial, because a domain only contains one data type descriptor). This is mainly useful for joining with other instances of such identifiers. (The specific format of the identifier is not defined and not guaranteed to remain the same in future versions.) |

## `user_defined_types`

The view `user_defined_types` currently contains all composite types defined in the current database. Only those types are shown that the current user has access to (by way of being the owner or having some privilege).

SQL knows about two kinds of user-defined types: structured types (also known as composite types in PostgreSQL) and distinct types (not implemented in PostgreSQL). To be future-proof, use the column `user_defined_type_category` to differentiate between these. Other user-defined types such as base types and enums, which are PostgreSQL extensions, are not shown here. For domains, see `infoschema-domains` instead.

| Column | Type | Description |
| --- | --- | --- |
| `user_defined_type_catalog` | `sql_identifier` | Name of the database that contains the type (always the current database) |
| `user_defined_type_schema` | `sql_identifier` | Name of the schema that contains the type |
| `user_defined_type_name` | `sql_identifier` | Name of the type |
| `user_defined_type_category` | `character_data` | Currently always `STRUCTURED` |
| `is_instantiable` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `is_final` | `yes_or_no` | Applies to a feature not available in PostgreSQL |
| `ordering_form` | `character_data` | Applies to a feature not available in PostgreSQL |
| `ordering_category` | `character_data` | Applies to a feature not available in PostgreSQL |
| `ordering_routine_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `ordering_routine_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `ordering_routine_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `reference_type` | `character_data` | Applies to a feature not available in PostgreSQL |
| `data_type` | `character_data` | Applies to a feature not available in PostgreSQL |
| `character_maximum_length` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `character_octet_length` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `character_set_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `character_set_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_catalog` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_schema` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `collation_name` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `numeric_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `numeric_precision_radix` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `numeric_scale` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `datetime_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `interval_type` | `character_data` | Applies to a feature not available in PostgreSQL |
| `interval_precision` | `cardinal_number` | Applies to a feature not available in PostgreSQL |
| `source_dtd_identifier` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
| `ref_dtd_identifier` | `sql_identifier` | Applies to a feature not available in PostgreSQL |
