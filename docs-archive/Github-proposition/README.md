# Dézign’Baillies

**See your database. Understand what changed. Get the SQL to fix it.**

Dézign’Baillies is a Windows desktop application that reads the structure of SQL Server, PostgreSQL and SQLite databases. It draws them, compares them and, for SQL Server, writes the migration script.

![Comparison of two databases with the migration script beside it](images/script.png)

> [!NOTE]
> The project is young and under active development. There is no installer yet: you build it from the source.

## Why

Production is behind development, and nobody kept the SQL of the changes. Choose the two databases, look at what is different, keep what you want, and read the script before you run it yourself.

## What it does

### Draw a database

- Diagrams of the tables and of the foreign keys that really exist. Nothing is guessed.
- For a large database, start from one table and click your way through its neighbors.
- Perspectives: save a set of tables about one subject, and open it again later.
- Choose the columns to show, mark your favorites, and save the diagram as a `.drawio` file.

![Diagram of a small shop database](images/diagram.png)

### Read views, procedures and functions

Select one to see its SQL and the tables that it uses. From a table, find what uses it.

![A view, its tables and its SQL text](images/view.png)

### Compare two databases

- Tables, columns, keys, indexes, constraints, triggers, views, procedures and functions, and what is specific to each engine.
- SQL texts are shown side by side, line by line.
- When something could not be read, the screen says so. It never reports it as identical or missing.

![List of the differences between two databases](images/comparison.png)

### Write the migration script (SQL Server only)

- Check the differences that you want. The script follows your choices.
- The commands are in the right order, with foreign keys, constraints and dependent views taken into account.
- Everything is in one transaction: the first error cancels all the changes.
- **Deletions are only written as comments.** Data loss risks are listed at the top.
- Edit the script in place. Syntax errors are underlined, with the official parser from Microsoft.

**The application never runs the script.** Back up the database, and try the script on a copy first.

## Supported databases

| | SQL Server | PostgreSQL | SQLite |
|---|:---:|:---:|:---:|
| Diagrams and perspectives | ✓ | ✓ | ✓ |
| Comparison | ✓ | ✓ | ✓ |
| Migration script | ✓ | not yet | not yet |
| Syntax check | ✓ | not yet | not yet |

Two compared databases must have the same type.

## Your data

- An analysis reads the structure of a database. It does not read the rows of your tables.
- Everything is saved in a local file on your computer.
- Saved passwords are encrypted by Windows for your user account.

## Build it

You need Windows, a .NET SDK that can build .NET 10, and the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which shows the diagrams.

```powershell
git clone https://github.com/alamasonthe/DezignBaillies.git
cd DezignBaillies/Code/DezignBaillies
dotnet run --project src/Interface/DezignBaillies
```

Then follow the [user guide](USER-GUIDE.md).

## How it is made

C#, WPF and .NET 10. The domain knows no database engine. Each engine, diagram generator and diagram viewer is a module, loaded at startup from its `module.json`. If one module fails, the others stay available.

The developer documentation is in [docs](../index.md), in French.

## Built with

[draw.io](https://github.com/jgraph/drawio) · [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) · [MSAGL](https://github.com/microsoft/automatic-graph-layout) · [ScriptDom](https://github.com/microsoft/SqlScriptDOM) · [Npgsql](https://www.npgsql.org) · [Entity Framework Core](https://learn.microsoft.com/ef/core/) · [Fluent icons](https://github.com/microsoft/fluentui-system-icons)

## License

*To be decided.* Without a license, nobody else may legally reuse the code.
