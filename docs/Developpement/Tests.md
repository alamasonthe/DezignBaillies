# Structure et nommage des projets de tests

Pour les tests unitaires et d’intégration, **le dossier indique la nature du test et le nom du projet réunit la couche et le projet testé**. Ainsi, `Unit → Infrastructure.SettingsJson` désigne les tests unitaires de `SettingsJson` dans la couche `Infrastructure`. Le point fait partie du nom et les deux éléments forment un seul nœud dans Visual Studio.

## Explorateur de solutions et arborescence physique

Sous `Code/DezignBaillies/test`, chaque projet se trouve directement dans le dossier de sa nature. Reproduire ce classement dans `DezignBaillies.slnx`. Les feuilles du schéma représentent les projets existants et leurs répertoires sur disque.

```text
test
├── Architecture
│   └── DezignBaillies.ArchitectureTests
├── Integration
│   ├── Infrastructure.ModuleProvider
│   ├── Infrastructure.PersistenceSqlite
│   ├── Infrastructure.SettingsJson
│   ├── Infrastructure.TextFiles
│   ├── Interface.Modules
│   ├── Modules.PostgreSQL
│   └── Modules.SqlServer
└── Unit
    ├── Domain.DezignBaillies.Application
    ├── Infrastructure.DocumentationHtml
    ├── Infrastructure.DocumentationMarkdown
    ├── Infrastructure.SettingsJson
    ├── Infrastructure.TextProtectionDpapi
    ├── Interface.Services
    ├── Interface.TestSupport
    ├── Interface.Theming
    ├── Interface.ViewModels
    ├── Interface.Views
    ├── Modules.DrawIOMsagl
    ├── Modules.DrawIOWPF
    ├── Modules.PostgreSQL
    ├── Modules.SQLite
    └── Modules.SqlServer
```

Le projet transversal `DezignBaillies.ArchitectureTests` conserve son nom. Il vérifie les [règles d’architecture](Architecture.md) de l’ensemble de la solution.

## Créer un projet de tests unitaires ou d’intégration

1. Choisir `Unit` pour le comportement d’une unité isolée ou `Integration` pour les interactions entre composants ou avec une dépendance réelle. Créer un seul projet par couple **nature et projet testé**, dès le premier test. L’interface fait exception, car elle réunit plusieurs responsabilités : voir [Tests de l’interface](#tests-de-linterface).
2. Former le nom `<Couche>.<Projet>` à partir du dossier de couche sous `src` et du nom complet du fichier de production sans `.csproj`. Par exemple, `src/Domain/DezignBaillies.Application` donne `Domain.DezignBaillies.Application`. Ne pas ajouter de suffixe de test ni de dossier intermédiaire de couche.
3. Utiliser le même nom pour le répertoire, le fichier projet sans extension, le projet affiché et l’assembly. Laisser le SDK déduire `AssemblyName` du nom du fichier projet.
4. Définir `RootNamespace` dans le fichier projet et le `namespace` des classes de tests sur `Unit` ou `Integration`. Conserver cette valeur dans les sous-dossiers. Utiliser la même nature pour le trait xUnit, par exemple `[Trait("Nature", "Unit")]`.
5. Reproduire à l’intérieur du projet les sous-dossiers du code testé. Les tests d’une classe située à la racine restent à la racine. Adapter les chemins des `ProjectReference` et, si nécessaire, les déclarations `InternalsVisibleTo` au nom de l’assembly.

### Exemple pour SettingsJson

Les deux projets portent volontairement le même nom. Leurs chemins depuis la racine de la solution les distinguent.

```text
test/Unit/Infrastructure.SettingsJson/Infrastructure.SettingsJson.csproj
test/Integration/Infrastructure.SettingsJson/Infrastructure.SettingsJson.csproj
```

Chacun produit `Infrastructure.SettingsJson.dll` dans son propre répertoire de sortie. Conserver les sorties séparées lors de la collecte des assemblies. Pour lancer une seule suite, cibler le chemin de son fichier `.csproj`.

### Tests de l’interface

Les tests de `src/Interface` sont séparés par responsabilité. Ajouter un test dans le projet qui correspond à la classe testée :

| Projet | Contenu |
|---|---|
| `Unit/Interface.Theming` | Thèmes, icônes et couleurs du SQL |
| `Unit/Interface.Services` | `Services` et `Adapters` |
| `Unit/Interface.ViewModels` | View models, dans les mêmes sous-dossiers que `ViewModels` |
| `Unit/Interface.Views` | Fenêtre principale, pages et dialogues réels |
| `Integration/Interface.Modules` | Interface avec les vrais modules SQLite et PostgreSQL |

`Unit/Interface.TestSupport` n’est pas un projet de tests. Cette bibliothèque contient les doublures et les données utilisées par plusieurs de ces projets. Une doublure utilisée par un seul projet reste dans ce projet.

WPF n’accepte qu’une application par processus. Un projet qui a besoin de l’application n’a donc qu’un test qui appelle `WpfApplication.Run`. Dans `Interface.Views`, `ApplicationTests` lance les vérifications de chaque page.

### Modules de test

Le projet `Integration/Infrastructure.ModuleProvider` charge les vrais modules SQLite, SqlServer, PostgreSQL, DrawIOMsagl et DrawIOWPF, et des modules volontairement cassés. Leurs fichiers `module.json` se trouvent dans `TestModules`, un dossier par cas. Leurs classes sont dans `TestContributions.cs` : la compilation copie l’assembly de test à côté des manifestes qui l’utilisent.

### Visualiseur Draw.io

Le projet `Unit/Modules.DrawIOWPF` utilise le vrai navigateur WebView2, dans une fenêtre placée hors de l’écran. Le runtime WebView2 doit donc être installé.

### Module SQL Server

Le projet `Integration/Modules.SqlServer` crée une instance LocalDB temporaire, y exécute `Shop.sql`, puis la supprime avec son dossier. Il n’utilise aucun serveur existant. Si SQL Server LocalDB n’est pas installé, ses tests sont ignorés avec la raison.

Les authentifications Microsoft Entra sont vérifiées jusqu’à la chaîne de connexion seulement, car elles demandent un annuaire Entra.

### Module PostgreSQL

Le projet `Integration/Modules.PostgreSQL` crée un serveur PostgreSQL dans un dossier temporaire, avec ses certificats, un port libre et un accès limité à cet ordinateur. Il exécute `shop.sql` et `links.sql`, puis arrête le serveur et supprime le dossier. Il n’utilise aucun serveur existant.

Il cherche les programmes de PostgreSQL dans cet ordre :

1. Le dossier `bin` donné par la variable d’environnement `DEZIGNBAILLIES_POSTGRESQL_BIN`. Elle permet d’utiliser une [archive portable](https://www.enterprisedb.com/download-postgresql-binaries), sans installation.
2. La version la plus récente dans `Program Files\PostgreSQL`.

Sans PostgreSQL, la solution compile et ces tests sont ignorés avec la raison.

### Base de données de test

Le projet `Integration/Infrastructure.PersistenceSqlite` utilise uniquement des fichiers temporaires. `NextVersionStorage` y joue le rôle de la version suivante de l’application, avec une migration de plus, pour vérifier la copie, la mise à jour et le refus d’une base plus récente.

## Explorateur de tests

Dans **Group By** (Regrouper par), sélectionner **Namespace → Project → Class**, dans cet ordre. Ce réglage est local à Visual Studio. Le namespace fournit la nature, le projet fournit le nom complet et la classe regroupe les méthodes. Réserver les traits au filtrage pour éviter les libellés tels que `Nature [Unit]`.

La vue attendue jusqu’aux classes est la suivante. Les méthodes apparaissent sous leur classe.

```text
Architecture
└── DezignBaillies.ArchitectureTests
    ├── BootstrapTests
    ├── DomainTests
    ├── InfrastructureTests
    ├── InterfaceLayerTests
    ├── InterfaceTests
    ├── ModuleTests
    └── SolutionTests
Integration
├── Infrastructure.ModuleProvider
│   └── FileModuleProviderTests
├── Infrastructure.PersistenceSqlite
│   ├── ApplicationStorageTests
│   └── DatabaseStructureTests
├── Infrastructure.SettingsJson
│   └── JsonSettingsStorageTests
├── Infrastructure.TextFiles
│   └── TextFileStorageTests
├── Interface.Modules
│   ├── ModuleLoadingTests
│   └── SqlDialectColorTests
├── Modules.PostgreSQL
│   └── DatabaseAnalysisTests
└── Modules.SqlServer
    ├── DatabaseAnalysisTests
    └── MigrationTests
Unit
├── Domain.DezignBaillies.Application
│   ├── CatalogServiceTests
│   ├── DatabaseComparisonServiceTests
│   ├── DatabaseDiagramServiceTests
│   ├── DatabaseExplorationServiceTests
│   ├── DatabaseNamingTests
│   ├── DatabaseServiceTests
│   ├── DatabaseStructureServiceTests
│   ├── DatabaseDocumentationServiceTests
│   ├── DefaultDisplayServiceTests
│   ├── DiagramContentServiceTests
│   ├── ModuleFeatureServicesTests
│   └── ObjectDependencyServiceTests
├── Infrastructure.DocumentationHtml
│   └── HtmlDocumentationFormatTests
├── Infrastructure.DocumentationMarkdown
│   └── MarkdownDocumentationFormatTests
├── Infrastructure.SettingsJson
│   └── SettingsJsonProcessorTests
├── Infrastructure.TextProtectionDpapi
│   └── TextProtectionTests
├── Interface.Services
│   ├── AnalysisServiceTests
│   ├── ConnectionsServiceTests
│   ├── DiagramServiceTests
│   ├── FilePathServiceTests
│   ├── ModulesAdapterTests
│   └── UserPreferencesServiceTests
├── Interface.Theming
│   ├── SqlHighlightingTests
│   └── ThemingTests
├── Interface.ViewModels
│   ├── ComparisonViewModelTests
│   ├── DatabaseListViewModelTests
│   ├── DiagramOptionsViewModelTests
│   ├── DiagramSelectionViewModelTests
│   ├── DiagramViewModelTests
│   ├── DisplaySettingsViewModelTests
│   ├── DocumentationViewModelTests
│   ├── FavoriteMarksViewModelTests
│   ├── PanelsViewModelTests
│   ├── PerspectivesViewModelTests
│   └── WorkspaceViewModelTests
├── Interface.Views
│   └── ApplicationTests
├── Modules.DrawIOMsagl
│   ├── DiagramGenerationTests
│   └── DrawIOSettingsTests
├── Modules.DrawIOWPF
│   ├── DiagramViewerTests
│   └── PageThemeTests
├── Modules.PostgreSQL
│   ├── ConnectionPageTests
│   ├── ConnectionSettingsTests
│   ├── ConnectionStringFactoryTests
│   └── SqlSyntaxTests
├── Modules.SQLite
│   ├── ConnectionPageTests
│   ├── DatabaseAnalysisConnectionTests
│   └── DatabaseAnalysisStructureTests
└── Modules.SqlServer
    ├── ColumnTypeTextTests
    ├── ConnectionPageTests
    ├── ConnectionSettingsTests
    ├── ConnectionStringFactoryTests
    └── MigrationTextTests
```

## Vérification après une création ou un renommage

1. Dans l’Explorateur de solutions, développer `test` et comparer les projets au premier schéma et aux chemins sur disque. Vérifier que les anciens dossiers ont disparu.
2. Restaurer les dépendances et vérifier que l’onglet **Installed** du gestionnaire NuGet charge les paquets de chaque projet concerné.
3. Dans l’Explorateur de tests, attendre la fin de la découverte, effacer les filtres et comparer chaque branche au second schéma jusqu’aux méthodes. Vérifier notamment que `SettingsJsonProcessorTests` apparaît sous `Unit` et `JsonSettingsStorageTests` sous `Integration`, chacun sous son nœud `Infrastructure.SettingsJson`.
4. Exécuter la solution et vérifier les résultats de chaque suite par chemin. Consigner séparément les contrôles des deux vues, de NuGet et de l’exécution. Signaler toute vérification restée en attente.
