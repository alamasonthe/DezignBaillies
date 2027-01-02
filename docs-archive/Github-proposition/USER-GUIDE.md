# User guide

## 1. Add a database

1. On the home page, select **New connection**, then the type of database.
2. Fill in the connection and test it. Give it a name that you will recognize, for example "Shop (production)".
3. Select **Connect**. The application reads the structure of the database.

![Home page with two saved databases](images/home.png)

The arrows on a line read the structure again. The pencil changes the connection. The trash can forgets the connection: the database itself is not changed.

## 2. Explore it

Select a database to open its diagram.

- Up to 50 tables, the whole database is drawn. Above that, choose a table on the left.
- When you start from a table, select another one in the diagram to add its neighbors. Select it again to remove them.
- The icons on the left panel show the tables, the views, the procedures, the functions and the perspectives. An icon only appears when the database has such objects.
- The buttons above the diagram choose the layout and the columns to show. The disk icon saves the diagram.

## 3. Compare two databases

On the home page, or in the menu at the top left, choose **Compare databases**.

1. **Reference** is the model, for example the development database.
2. **Compared with** is the other one, for example production.
3. If a database changed since its last analysis, select the arrows beside it first.

![List of the differences](images/comparison.png)

A row under a table is a part of it: a column, a key, an index. **Filter** hides the kinds of results that you do not need.

## 4. Prepare a migration script (SQL Server)

1. Under the list, select **Create migration script from… to…**. The script changes the compared database so that it matches the reference.
2. Uncheck what you do not want. The script is written again.
3. Read the top of the script: data loss risks, warnings, and what is not done.
4. To really delete something, remove the comment marks in front of its commands.
5. Edit the script if needed, then save it. The proposed file name has the two databases and the day, for example `Migration Dev Prod 20261230.sql`.

![Script beside the comparison](images/script.png)

Once you edit the script, it no longer follows the check boxes. **Write again** replaces your text, after a confirmation.

## 5. Run the script

The application never does it for you.

1. Back up the database.
2. Try the script on a copy, with SQL Server Management Studio or `sqlcmd`.
3. Look for the message **The whole script was run.** Without it, nothing was changed.
4. Read the structure again in the application and compare: only what you left out should remain.

"No syntax error found" only means that the SQL is well written. Your data can still refuse a change, for example a unique index on duplicate values.

## What the script does not do

- It does not recognize a renamed table. It sees a new table and an old one, and moves no data. For a column that may have been renamed, it proposes the command as a comment.
- It adds new columns at the end of the table.
- Permissions on an object that must be created again are lost. A warning says so.
- It does not change the auto-increment of an existing column, table types or partitions. They are listed as not done.
