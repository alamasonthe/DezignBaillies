using DezignBaillies.Contracts.Structure;

namespace SQLite.Migrations;

/// <summary>Writes the indexes, the views and the triggers, always from the SQL text that SQLite keeps.</summary>
internal class ObjectWriter(MigrationPlan plan, MigrationScript script)
{
    /// <summary>A view that is created again would lose the triggers that changed after its analysis.</summary>
    internal void CheckAnalysis()
    {
        foreach (var (_, view) in plan.GetChanged<IView>().Where(IsTextChanged))
            script.AddAnalysisCheck(MigrationCommand.CreateTextsCheck($"The triggers of {view.Name} are still the ones of the saved structure", view.Name, view.Indexes, view.Triggers));
    }

    internal void DeleteChanged()
    {
        var indexes = plan.GetChanged<IIndex>().Select(item => item.Compared.Name).ToList();
        var triggers = plan.GetChanged<ITrigger>().Select(item => item.Compared.Name).ToList();
        var views = plan.GetChanged<IView>().Where(IsTextChanged).Select(item => item.Compared.Name).ToList();
        Delete("Index", indexes);
        Delete("Trigger", triggers);
        Delete("View", views);
    }

    private void Delete(string kind, IList<string> names)
    {
        foreach (var name in names)
            script.Add($"{kind} {SqlText.Quote(name)}, created again below", [CreateDeletion(kind, name), MigrationCommand.CreateExistenceCheck($"The old {kind.ToLowerInvariant()} {name} is deleted", kind.ToLowerInvariant(), name, false)]);
    }

    private static MigrationCommand CreateDeletion(string kind, string name) => new($"DROP {kind.ToUpperInvariant()} {SqlText.Quote(name)};");

    internal static MigrationCommand GetCreation(string? definition) => new(SqlText.Terminate(definition ?? ""));

    // The columns of a view can change with its tables, and its text stays the same.
    private static bool IsTextChanged((IView Reference, IView Compared) item) => item.Reference.Definition != item.Compared.Definition;

    internal void CreateIndexes()
    {
        foreach (var table in plan.NewTables)
        {
            foreach (var index in table.Indexes)
            {
                if (plan.GetNewPartObstacle(index) is { } reason)
                    script.AddOmission($"Index {SqlText.Quote(index.Name)} of {SqlText.Quote(table.Name)}: {reason}");
                else
                    Create("Index", index.Name, index.Definition, table.Name);
            }
        }

        foreach (var change in plan.Tables)
        {
            foreach (var index in change.After.Indexes)
            {
                var isNew = !change.Present.Indexes.Contains(index);
                if (isNew || change.IsRebuilt)
                    Create("Index", index.Name, index.Definition, change.After.Name,
                        isNew && index.IsUnique ? new MigrationWarning("If two rows have the same values in these columns, nothing is changed.") : null);
            }
        }
    }

    private void Create(string kind, string name, string? definition, string ownerName, MigrationWarning? warning = null) =>
        script.Add($"{kind} {SqlText.Quote(name)} of {SqlText.Quote(ownerName)}",
            [GetCreation(definition), MigrationCommand.CreateExistenceCheck($"The {kind.ToLowerInvariant()} {name} exists", kind.ToLowerInvariant(), name, true)], warning);

    // SQLite reads the text of a view only when somebody uses it, so their order does not matter.
    internal void CreateViews()
    {
        foreach (var view in plan.GetNew<IView>().Concat(plan.GetChanged<IView>().Where(IsTextChanged).Select(item => item.Reference)))
            script.Add($"View {SqlText.Quote(view.Name)}", [GetCreation(view.Definition), MigrationCommand.CreateExistenceCheck($"The view {view.Name} exists", "view", view.Name, true)]);
        foreach (var (reference, _) in plan.GetChanged<IView>().Where(item => !IsTextChanged(item)))
            script.AddOmission($"View {SqlText.Quote(reference.Name)}: nothing to do. Its text is the same, and its columns follow the ones of its tables.");
    }

    internal void CreateTriggers()
    {
        foreach (var table in plan.NewTables)
            CreateNewTriggers(table.Triggers, table.Name);
        foreach (var view in plan.GetNew<IView>())
            CreateNewTriggers(view.Triggers, view.Name);

        // A trigger disappears with its table or its view.
        foreach (var change in plan.Tables)
            CreateTriggers(change.Present.Triggers, change.After.Triggers, change.After.Name, change.IsRebuilt);
        foreach (var view in MigrationPlan.GetViews(plan.Compared))
            CreateTriggers(view.Triggers, view.Triggers.Select(plan.GetFinal).Concat(plan.GetNew<ITrigger>(view)).ToList(), view.Name, IsTextChanged((plan.GetFinal(view), view)));
    }

    private void CreateNewTriggers(IList<ITrigger> triggers, string ownerName)
    {
        foreach (var trigger in triggers)
        {
            if (plan.GetNewPartObstacle(trigger) is { } reason)
                script.AddOmission($"Trigger {SqlText.Quote(trigger.Name)} of {SqlText.Quote(ownerName)}: {reason}");
            else
                Create("Trigger", trigger.Name, trigger.Definition, ownerName);
        }
    }

    private void CreateTriggers(IList<ITrigger> present, IList<ITrigger> triggers, string ownerName, bool isOwnerCreatedAgain)
    {
        foreach (var trigger in triggers.Where(trigger => isOwnerCreatedAgain || !present.Contains(trigger)))
            Create("Trigger", trigger.Name, trigger.Definition, ownerName);
    }
}
