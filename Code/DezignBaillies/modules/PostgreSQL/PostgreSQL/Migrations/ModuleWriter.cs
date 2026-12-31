using DezignBaillies.Contracts.Structure;

namespace PostgreSQL.Migrations;

/// <summary>Writes the views, the functions and the procedures.</summary>
internal class ModuleWriter(MigrationPlan plan, RebuiltObjects rebuilt, TableWriter tables)
{
    private IEnumerable<IDependentObject> PresentModules => MigrationPlan.GetRoutines(plan.Compared).Concat(MigrationPlan.GetViews(plan.Compared));

    internal static string GetDescription(IDependentObject module) => module is IView view ? $"{(RebuiltObjects.IsMaterialized(view) ? "Materialized view" : "View")} {SqlText.GetName(view)}"
        : $"{(module is IStoredProcedure ? "Procedure" : "Function")} {SqlText.GetName(module.SchemaName, module.Name)}";

    internal static string GetDeletion(IDependentObject module) => module is IView view ? $"DROP {(RebuiltObjects.IsMaterialized(view) ? "MATERIALIZED VIEW" : "VIEW")} {SqlText.GetName(view)};" : new RoutineText(module).GetDeletion();

    private static string GetName(IDependentObject module) => module is IView ? module.Name : new RoutineText(module).Name;

    internal IEnumerable<MigrationStep> RemoveRebuilt() => PresentModules.Where(rebuilt.Modules.Contains).Select(module => new MigrationStep
    {
        SchemaName = module.SchemaName,
        Name = GetName(module),
        References = plan.GetReferences(module),
        Commands =
        [
            MigrationCommand.Create($"{GetDescription(module)}, created again below, because PostgreSQL cannot change it or what it uses", GetDeletion(module),
                new MigrationWarning($"The permissions, the owner and the comments of this object{(module is IView ? ", and the default values of its columns," : "")} are lost. Give them again after the script."))
        ]
    });

    internal IEnumerable<MigrationStep> GetSteps(bool isView) => plan.GetNew<IDependentObject>().Concat(PresentModules).Where(module => module is IView == isView).Select(module =>
    {
        var isNew = plan.GetNew<IDependentObject>().Contains(module);
        var final = plan.GetFinal(module);
        return new MigrationStep
        {
            SchemaName = module.SchemaName,
            Name = GetName(module),
            References = plan.GetReferences(final),
            Commands = [.. isNew || rebuilt.Modules.Contains(module) ? Create(final) : plan.IsChosen(module) ? Replace(final, module) : [], .. GetIndexes(module, isNew)]
        };
    });

    private static IList<MigrationCommand> Create(IDependentObject module) => module.Definition is not { } definition ? []
        : [MigrationCommand.Create(GetDescription(module), module is IView ? SqlText.End(definition) : new RoutineText(module).GetCreation(false))];

    private static IList<MigrationCommand> Replace(IDependentObject final, IDependentObject present)
    {
        var name = GetDescription(present);
        if (final.Definition == present.Definition)
            return [MigrationCommand.CreateOmission($"{name}: its SQL text is the same. Its columns follow the objects that it uses.")];

        var command = MigrationCommand.Create(name, final is IView ? SqlText.End($"CREATE OR REPLACE {final.Definition!["CREATE ".Length..]}") : new RoutineText(final).GetCreation(true));
        return final.Name == present.Name ? [command]
            : [command, MigrationCommand.CreateOmission($"{name}: it is now like the model, but the comparison still shows it, because the number of routines with this name is not the same.")];
    }

    private IEnumerable<MigrationCommand> GetIndexes(IDependentObject module, bool isNew) => module is not IView ? []
        : isNew ? tables.ChangeParts([], plan.GetParts(module).Where(part => !part.IsLate), false)
        : tables.ChangeParts(plan.GetParts(module).Where(part => !part.IsLate), plan.GetNewParts(module).Where(part => !part.IsLate), rebuilt.Modules.Contains(module));
}
