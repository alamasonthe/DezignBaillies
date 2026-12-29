using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts.Databases;

namespace SqlServer.Migrations;

/// <summary>Writes the views, the functions, the procedures and the triggers, each one after the ones that it uses.</summary>
internal class ModuleWriter(MigrationPlan plan, MigrationScript script)
{
    // By name, because the same view exists in both structures.
    private ISet<string> Written { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // The objects that SQL Server must read again, because the columns of what they use changed.
    private ISet<object> Refreshed { get; set; } = new HashSet<object>(ReferenceEqualityComparer.Instance);

    private static string GetName(IDependentObject module) => SqlText.GetName(module.SchemaName, module.Name);

    private static string GetKind(IDependentObject module) => module switch
    {
        IView => "View",
        IFunction => "Function",
        _ => "Procedure"
    };

    private static IEnumerable<IDependentObject> GetUsed(IDependentObject module) =>
        module.Dependencies is { } used ? used.Views.Concat<IDependentObject>(used.Functions).Where(item => item != module) : [];

    #region Views, functions and procedures

    // The ones that use others are deleted first.
    internal void DeleteRebuiltModules()
    {
        var remaining = plan.RebuiltModules.Cast<IDependentObject>().ToList();
        while (remaining.Count > 0)
        {
            var next = remaining.FirstOrDefault(module => !remaining.Any(other => other != module && GetUsed(other).Contains(module))) ?? remaining[0];
            remaining.Remove(next);
            script.Add($"{GetKind(next)} {GetName(next)}, created again below. It has SCHEMABINDING, so SQL Server refuses to change what it uses.",
                $"DROP {GetKind(next).ToUpperInvariant()} {GetName(next)};",
                new MigrationWarning("The permissions given on this object are lost. Give them again after the script."));
        }
    }

    // A default, a calculation or a condition can call a function, which must then exist before the table.
    internal void WriteFunctionsOfTables()
    {
        foreach (var function in plan.GetNew<IFunction>().Where(function => IsUsedByTables(function, plan.Reference)))
            WriteWithUsed(function);
    }

    private static bool IsUsedByTables(IDependentObject function, IDatabaseStructure structure) => structure.Schemas.SelectMany(schema => schema.Tables)
        .SelectMany(table => table.Columns.SelectMany(column => new[] { column.DefaultExpression, column.ComputedExpression }).Concat(table.CheckConstraints.Select(item => item.Expression)))
        .Any(expression => expression?.Contains($"{GetName(function)}(", StringComparison.OrdinalIgnoreCase) == true);

    internal void WriteModules()
    {
        FindRefreshed();
        foreach (var module in plan.GetNew<IDependentObject>().Concat(plan.ComparedModules).Where(module => module is not IStoredProcedure))
            WriteWithUsed(module);

        // A procedure can use what does not exist yet, so its place does not matter.
        foreach (var module in plan.GetNew<IStoredProcedure>().Concat(plan.ComparedModules.OfType<IStoredProcedure>()))
            WriteWithUsed(module);
    }

    private void FindRefreshed()
    {
        var modules = plan.ComparedModules.Where(module => module is not IStoredProcedure && !MigrationPlan.HasSchemaBinding(module)).ToList();
        var isComplete = false;
        while (!isComplete)
        {
            var found = modules.Where(module => !Refreshed.Contains(module) && ((module is IView && plan.IsChosen(module)) || (module.Dependencies is { } used
                && (used.Tables.Any(plan.ChangedTables.Contains) || GetUsed(module).Any(item => Refreshed.Contains(item) || plan.IsChosen(item) || plan.RebuiltModules.Contains(item)))))).ToList();
            foreach (var module in found)
                Refreshed.Add(module);
            isComplete = found.Count == 0;
        }
    }

    /// <param name="module">A new object of the reference, or an object of the compared database.</param>
    private void WriteWithUsed(IDependentObject module)
    {
        // The name is added before the others are read, so a function that calls itself stops here.
        if (!Written.Add(GetName(module)))
            return;

        var isNew = plan.GetNew<IDependentObject>().Contains(module);
        var final = plan.GetFinal(module);
        if (module is not IStoredProcedure)
        {
            foreach (var used in GetUsed(final))
            {
                var next = plan.GetNew<IDependentObject>().Concat(plan.ComparedModules).FirstOrDefault(item => SqlText.AreSame(GetName(item), GetName(used)));
                if (next is not null)
                    WriteWithUsed(next);
            }
        }

        if (isNew || plan.RebuiltModules.Contains(module))
            Create(final, isNew);
        else if (plan.IsChosen(module) && final.Definition != module.Definition)
            Alter(final, module);
        else if (Refreshed.Contains(module))
            Refresh(module);
        else if (plan.IsChosen(module))
            script.AddOmission($"{GetKind(module)} {GetName(module)}: its SQL text is the same. Its other details follow the objects that it uses.");
        if (module is IView view)
            WriteViewIndexes(view, (IView)final, isNew || plan.RebuiltModules.Contains(module) || (plan.IsChosen(module) && final.Definition != module.Definition));
    }

    private void Create(IDependentObject module, bool isNew)
    {
        var name = $"{GetKind(module)} {GetName(module)}";
        if (module.Definition is null)
        {
            script.AddOmission($"{name}: its SQL text was not read, for example because it is encrypted or written in .NET.");
            return;
        }

        var sql = new ModuleText(module.Definition).Write(false, module.SchemaName, module.Name);
        if (isNew && module is not IStoredProcedure && GetMissing(module) is { Count: > 0 } missing)
            script.AddOmission($"{name} needs objects that are missing and were not chosen: {string.Join(", ", missing)}.", sql);
        else
            script.AddModule(name, sql, GetTextWarning(module.Definition, module.Name));
    }

    private static MigrationWarning? GetTextWarning(string definition, string name)
    {
        var text = new ModuleText(definition);
        return !text.IsReadable ? new("The syntax of this text is not recognized, so its name and its schema were not checked.")
            : text.GetOldName(name) is { } oldName ? new($"In the model, the SQL text still has the old name {SqlText.Quote(oldName)}. The new one replaces it here, so the comparison will still show a difference.")
            : null;
    }

    private IList<string> GetMissing(IDependentObject module) => module.Dependencies is not { } used ? []
        : used.Tables.Where(table => !plan.WillExist(table)).Select(SqlText.GetName)
            .Concat(GetUsed(module).Where(item => !plan.WillExist(item)).Select(GetName)).ToList();

    private void Alter(IDependentObject reference, IDependentObject compared)
    {
        var name = $"{GetKind(compared)} {GetName(compared)}";
        if (reference.Definition is null)
        {
            script.AddOmission($"{name}: its new SQL text was not read, for example because it is encrypted or written in .NET.");
            return;
        }

        var text = new ModuleText(reference.Definition);
        if (!text.IsReadable)
            script.AddOmission($"{name}: the syntax of its new SQL text is not recognized.", reference.Definition);
        else if (compared is IFunction && IsUsedByTables(compared, plan.Compared))
            script.AddOmission($"{name}: a table uses this function in a default, a calculation or a condition, so SQL Server refuses to change it.",
                text.Write(true, compared.SchemaName, compared.Name));
        else if (compared is not IStoredProcedure && GetMissing(reference) is { Count: > 0 } missing)
            script.AddOmission($"{name} needs objects that are missing and were not chosen: {string.Join(", ", missing)}.", text.Write(true, compared.SchemaName, compared.Name));
        else if (compared is IFunction && compared.Definition is { } old && new ModuleText(old).ReturnKind != text.ReturnKind)
        {
            var users = plan.ComparedModules.Where(module => module is not IStoredProcedure && !plan.IsChosen(module) && GetUsed(module).Contains(compared)).Select(GetName).ToList();
            if (users.Count > 0)
            {
                script.AddOmission($"{name} returns another kind of result, so the present text of what uses it would not work any more: {string.Join(", ", users)}.",
                    $"DROP FUNCTION {GetName(compared)};\nGO\n{text.Write(false, compared.SchemaName, compared.Name)}");
                return;
            }

            script.Add($"{name} returns another kind of result, so it must be deleted, then created again", $"DROP FUNCTION {GetName(compared)};",
                new MigrationWarning("The permissions given on this object are lost. Give them again after the script."));
            script.AddModule(name, text.Write(false, compared.SchemaName, compared.Name), GetTextWarning(reference.Definition, compared.Name));
        }
        else
            script.AddModule(name, text.Write(true, compared.SchemaName, compared.Name), GetTextWarning(reference.Definition, compared.Name));
    }

    // Only a view and a function that contains one query keep the list of their columns.
    private void Refresh(IDependentObject module)
    {
        var isKept = module is IView { Columns.Count: > 0 } || (module.Definition is { } definition && new ModuleText(definition).ReturnKind == "SelectFunctionReturnType");
        if (isKept)
            script.Add($"{GetKind(module)} {GetName(module)}: read again, because what it uses changed", $"EXEC sys.sp_refreshsqlmodule {SqlText.GetText(GetName(module))};");
        else if (plan.IsChosen(module))
            script.AddOmission($"{GetKind(module)} {GetName(module)}: SQL Server could not evaluate it during the analysis. Check it after the script.");
    }

    // SQL Server deletes the indexes of a view when it is altered.
    private void WriteViewIndexes(IView view, IView final, bool isWritten)
    {
        var tables = new TableWriter(plan, script);
        var indexes = plan.GetNew<IIndex>(view)
            .Concat(view.Indexes.Where(index => isWritten || plan.Rebuilt.Contains(index)).Select(plan.GetFinal));
        foreach (var index in indexes.OrderByDescending(TableText.IsClustered))
            tables.CreateIndex(index, GetName(view), final.Columns, false);
    }

    #endregion

    #region Triggers

    internal void WriteTriggers()
    {
        foreach (var table in plan.GetNew<ITable>())
        {
            foreach (var trigger in table.Triggers)
                WriteTrigger(trigger, null, table.SchemaName, SqlText.GetName(table));
        }
        foreach (var view in plan.GetNew<IView>())
        {
            foreach (var trigger in view.Triggers)
                WriteTrigger(trigger, null, view.SchemaName, GetName(view));
        }

        var owners = plan.ComparedTables.Select(table => (Owner: (object)table, table.SchemaName, table.Name, table.Triggers))
            .Concat(plan.Compared.Schemas.SelectMany(schema => schema.Views).Select(view => (Owner: (object)view, view.SchemaName, view.Name, view.Triggers)));
        foreach (var (owner, schemaName, name, triggers) in owners)
        {
            foreach (var trigger in plan.GetNew<ITrigger>(owner))
                WriteTrigger(trigger, null, schemaName, SqlText.GetName(schemaName, name));
            foreach (var trigger in triggers.Where(trigger => plan.IsChosen(trigger) || plan.RebuiltModules.Contains(owner)))
                WriteTrigger(plan.GetFinal(trigger), plan.RebuiltModules.Contains(owner) ? null : trigger, schemaName, SqlText.GetName(schemaName, name));
        }

        foreach (var difference in plan.Differences.Where(difference => difference.Kind == KindNames.DatabaseTrigger && difference.ReferenceObject is ISpecificObject))
            WriteDatabaseTrigger((ISpecificObject)difference.ReferenceObject!, difference.ComparedObject as ISpecificObject);
    }

    private void WriteTrigger(ITrigger trigger, ITrigger? compared, string schemaName, string ownerName)
    {
        var name = SqlText.GetName(schemaName, trigger.Name);
        WriteTrigger($"Trigger {name} on {ownerName}", trigger.Definition, compared?.Definition, compared is not null, schemaName, trigger.Name);
        if (trigger.IsEnabled != (compared?.IsEnabled ?? true) || (!trigger.IsEnabled && trigger.Definition != compared?.Definition))
            WriteState(name, ownerName, trigger.IsEnabled, trigger.Definition is null && compared is null);
    }

    private void WriteDatabaseTrigger(ISpecificObject trigger, ISpecificObject? compared)
    {
        WriteTrigger($"Database trigger {SqlText.Quote(trigger.Name)}", trigger.Definition, compared?.Definition, compared is not null, "", trigger.Name);
        var isEnabled = SqlText.GetProperty(trigger, PropertyNames.Enabled) != "No";
        if (isEnabled != (compared is null || SqlText.GetProperty(compared, PropertyNames.Enabled) != "No"))
            WriteState(SqlText.Quote(trigger.Name), "DATABASE", isEnabled, trigger.Definition is null && compared is null);
    }

    private void WriteTrigger(string description, string? definition, string? oldDefinition, bool exists, string schemaName, string name)
    {
        if (exists && definition == oldDefinition)
            return;

        if (definition is null)
            script.AddOmission($"{description}: its SQL text was not read, for example because it is encrypted.");
        else if (exists && !new ModuleText(definition).IsReadable)
            script.AddOmission($"{description}: the syntax of its new SQL text is not recognized.", definition);
        else
            script.AddModule(description, new ModuleText(definition).Write(exists, schemaName, name, schemaName), GetTextWarning(definition, name));
    }

    private void WriteState(string name, string ownerName, bool isEnabled, bool isMissing)
    {
        if (!isMissing)
            script.Add($"Trigger {name} is {(isEnabled ? "enabled" : "disabled")} in the model", $"{(isEnabled ? "ENABLE" : "DISABLE")} TRIGGER {name} ON {ownerName};");
    }

    #endregion

    internal void WriteDeletions()
    {
        foreach (var difference in plan.GetRemoved<ITrigger>())
            script.AddInactive($"Delete the trigger {SqlText.GetName(difference.SchemaName, difference.Name)}", $"DROP TRIGGER {SqlText.GetName(difference.SchemaName, difference.Name)};");
        foreach (var difference in plan.Differences.Where(difference => difference.Kind == KindNames.DatabaseTrigger && difference.State == DifferenceEnum.OnlyInCompared))
            script.AddInactive($"Delete the database trigger {SqlText.Quote(difference.Name)}", $"DROP TRIGGER {SqlText.Quote(difference.Name)} ON DATABASE;");

        // The ones that use others are deleted first.
        var remaining = plan.GetRemoved<IDependentObject>().Select(difference => (IDependentObject)difference.ComparedObject!).ToList();
        while (remaining.Count > 0)
        {
            var next = remaining.FirstOrDefault(module => !remaining.Any(other => other != module && GetUsed(other).Contains(module))) ?? remaining[0];
            remaining.Remove(next);
            script.AddInactive($"Delete the {GetKind(next).ToLowerInvariant()} {GetName(next)}", $"DROP {GetKind(next).ToUpperInvariant()} {GetName(next)};");
        }
    }
}
