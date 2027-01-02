# Architecture hexagonale de Désign’Baillies

## Modèle commun et modules envisagés

Le cœur de l’application définit un modèle commun de schéma et les cas d’usage qui l’exploitent. Il communique avec les modules par des ports, c’est-à-dire des interfaces qui permettent de brancher différents adaptateurs sans modifier le modèle commun.

- **Contributions d’analyse.** Chaque contribution `DatabaseAnalysis` lit les métadonnées d’un moteur et les convertit vers le modèle commun. SQLite, SQL Server et PostgreSQL sont disponibles.
- **Contributions de génération.** Chaque contribution `DiagramGeneration` transforme le modèle commun en un format de sortie. Le fichier Draw.io (`.drawio`) est un premier candidat.
- **Contributions de visualisation.** Chaque contribution `DiagramVisualization` affiche un diagramme déjà généré.
- **Interface de navigation.** Elle s’appuie sur les cas d’usage de l’application pour afficher le schéma et permettre d’explorer les relations entre les tables.

Un module peut fournir plusieurs contributions. Leur déclaration et leur chargement sont décrits dans [Description et chargement des modules](Modules.md).

## Règles d’architecture

Ce document constitue le cahier des charges des tests d’architecture.

> **Toute dépendance est interdite sauf si ce document l’autorise explicitement.**

## Périmètre

Les règles couvrent les projets de production sous `src/`. Chaque projet appartient à
`Domain`, `Interface`, `Infrastructure` ou `Bootstrap` selon son emplacement.
`Contracts` désigne le projet `Domain/DezignBaillies.Contracts`.

Les autorisations s’appliquent aux références directes entre projets et à
l’utilisation des types d’un autre projet, même accessibles par transitivité.
Une autorisation ne crée aucune obligation de référence.
Les projets de test, les packages NuGet et le framework .NET sont hors périmètre.

## Dépendances autorisées

La ligne indique le projet source. La colonne indique la destination.
Chaque case concerne deux projets distincts.

| Source                  | Domain · Contracts | Domain · autres projets | Interface         | Infrastructure | Bootstrap |
| ----------------------- |:------------------:|:-----------------------:|:-----------------:|:--------------:|:---------:|
| Domain · Contracts      | —                  | Non                     | Non               | Non            | Non       |
| Domain · autres projets | Oui                | Oui                     | Non               | Non            | Non       |
| Interface               | Oui                | Non                     | Exception INT-001 | Non            | Oui       |
| Infrastructure          | Oui                | Non                     | Non               | Non            | Non       |
| Bootstrap               | Oui                | Oui                     | Non               | Oui            | —         |

Une flèche va du projet qui utilise une dépendance vers la destination autorisée.
Le schéma regroupe les projets par catégorie. Les liens internes à Domain sont
détaillés dans la matrice.

```mermaid
flowchart TB
    UI["Projets d'Interface"] --> B["Bootstrap"]
    B --> I["Projets d'Infrastructure"]
    subgraph D["Domain"]
        C["Contracts"]
        A["Projets de Domain"]
    end
    UI --> C
    B --> C
    B --> A
    I --> C
    A --> C
```

### Domain

- **DOM-001** — Contracts ne peut référencer aucun autre projet.
- DOM-002 - Les autres projets de Domain peuvent uniquement référencer des projets de Domain.
- **DOM-003** — Contracts ne déclare aucune classe.
- **DOM-004 à DOM-009** — Les projets de Domain n’accèdent ni aux fichiers, ni au réseau, ni aux bases de données, ni au système d’exploitation, ne démarrent aucun processus et ne chargent aucune DLL.
- **DOM-010** — Les projets de Domain n’utilisent que les packages NuGet approuvés, actuellement `SonarAnalyzer.CSharp`.
- **DOM-012** — Les projets de Domain n’utilisent que les espaces de noms .NET approuvés : `System`, `System.Collections`, `System.Collections.Generic`, `System.Globalization`, `System.Linq`, `System.Text`, `System.Text.RegularExpressions`, `System.Threading` et `System.Threading.Tasks`, plus le type `System.Reflection.MemberInfo`. Chaque nom est exact : `System` n’autorise pas `System.IO`. Ce que le compilateur ajoute est ignoré.

Les bases de données et leurs diagrammes sont répartis dans cinq dossiers, avec les mêmes noms dans Contracts et dans Application :

| Dossier | Contenu |
|---|---|
| `Databases` | Base enregistrée, son nom et sa connexion |
| `Structure` | Tout ce que l’analyse lit : tables, colonnes, clés, vues, procédures, dépendances, objets spécifiques. `IObjectDependencyService` suit les liens entre ces objets |
| `Diagrams` | Exploration de table en table (`ITableExplorationService`), contenu d’un diagramme (`IDiagramContentService`), puis génération (`IDatabaseDiagramService`) |
| `Display` | Ce que l’utilisateur prépare : perspectives, favoris, modèle et réglages d’affichage. `IDefaultDisplayService` lit dans les paramètres les colonnes montrées à l’ouverture d’une base et la limite des grandes bases |
| `Documentation` | Ce que l’on sait d’une base entière (`IDatabaseDocumentation`) : sa structure et ce qu’elle implique. Aucun texte ni mise en forme. |
| `Export` | Enregistrement de tout objet du domaine dans un fichier (`IExportService`), et liste des formats (`ExportFormatEnum`) |

### Interface

- **INT-001** — Un projet d’Interface peut uniquement référencer Bootstrap et Contracts. Seule l’application WPF `DezignBaillies` peut également référencer `DesignSystem` pour charger les thèmes et les icônes.
- **INT-002** — Un projet d’Interface n’utilise ni Entity Framework ni SQLite.

- **INT-013** — Un projet d’Interface n’accède ni au disque, ni au réseau, ni à une base de données. Le principe est celui de l’architecture hexagonale : ce sont des ressources extérieures, donc l’interface demande un contrat du domaine, réalisé par l’infrastructure. C’est aussi le D de SOLID : dépendre d’un contrat, pas d’un détail technique. `Path`, qui ne lit que du texte, les exceptions de fichier et les fenêtres de choix de Windows restent permis. Aucune exception.

#### Dossiers de l’application WPF

Le projet `DezignBaillies` est lui-même un adaptateur du domaine. Il ne contient donc ni entité ni règle métier. Chaque dossier a une seule responsabilité. Le suffixe des classes est celui de leur dossier.

| Dossier | Rôle | Suffixe |
| --- | --- | --- |
| `Views` | Fenêtres, pages et contrôles | |
| `ViewModels` | État et actions d’un écran ou d’une ligne de liste, rangés par sujet | `ViewModel` |
| `Services` | Ce que plusieurs écrans partagent : analyses, diagrammes, réglages, barre d’état, demandes à l’utilisateur | `Service` |
| `Adapters` | Conversion des objets du domaine en DTO ou en lignes de liste | `Adapter` |
| `Dtos` | Données simples à afficher | `Dto` |
| `Theming` | Thèmes, styles et icônes | |

- **INT-003** — Un DTO ne dépend d’aucun autre dossier ni d’une interface du domaine. Il peut contenir une énumération du domaine.
- **INT-004** — Un adaptateur ne dépend ni des services, ni des vues, ni du thème, ni de WPF. Il ne garde que ce que son constructeur reçoit.
- **INT-005** — Un service ne dépend ni des vues ni des view models.
- **INT-006** — Un view model ne dépend ni des vues, ni du thème, ni de WPF. Seul le type `GridLength` est autorisé : c’est la largeur d’une colonne, pas un contrôle.
- **INT-007** — Une vue n’appelle ni un service, ni un repository, ni un stockage du domaine.
- **INT-008** — Le thème ne dépend d’aucun autre dossier.
- **INT-009** — Le suffixe d’une classe est celui de son dossier, et réciproquement.
- **INT-010** — Seule la classe `App` est à la racine.
- **INT-011** — Seul `Theming/Styles` définit l’apparence. Ailleurs, dans les vues, `App.xaml` et les pages des modules, un fichier XAML ne contient ni `Style`, ni `ControlTemplate`, ni couleur, ni `FontFamily`, `FontSize`, `FontWeight`, `Foreground`, `Background`, `BorderBrush`, `BorderThickness`, `CornerRadius`, `Padding` ou `Opacity`. Le code C# de l’interface et des modules ne crée ni style ni template, et ne donne aucune de ces propriétés à un élément WPF. Une page choisit un style existant par sa clé. Elle garde le placement : `Margin`, `Width`, `Height`, alignements, lignes et colonnes.
- **INT-012** — Chaque ressource utilisée dans les vues, les styles et les pages des modules existe.
- **INT-014** — Les styles de `Theming/Styles` sont exactement ceux de la liste fermée `StyleCatalog`, dans `test/Architecture` : même clé, même type d’élément, même style de base. Un style en plus, en moins ou renommé est refusé. Seul François modifie cette liste.

Les styles sont un standard : une nouvelle page se construit avec les styles existants. Deux éléments qui ont le même rôle ont le même style, sur tous les écrans. À la question de créer un style, la réponse est non, sauf accord de François pour ce style précis.

Les styles sont dans `Theming/Styles`, avec un fichier par famille visuelle : boutons, champs, barres, listes… `Styles.xaml` les réunit. Une clé dit ce qu’est l’élément, jamais l’écran où il se trouve : `Button.PrimaryCommand`, `List.Row`. Les polices, tailles et espacements communs sont dans `Measures.xaml`, et les couleurs dans les palettes de `DesignSystem` (`App.Surface`, `App.Accent`…). Une couleur s’utilise avec `DynamicResource`, car le thème peut changer. Un fichier fusionne lui-même les fichiers dont il utilise les styles.

Les exceptions connues sont écrites dans les tests, qui échouent aussi quand l’une d’elles devient inutile :

| Règle | Exception | Raison |
| --- | --- | --- |
| INT-009 | `ViewModelFactory`, `IConnectionDialog` | Dans `ViewModels`, la première crée les view models et la seconde décrit la fenêtre qui affiche l’un d’eux. Exception durable |
| INT-009 | `IMessageDialog`, `IFileDialog` | Dans `Services`, ces contrats décrivent les dialogues que les vues affichent. Exception durable |
| INT-009 | `ThemeService` | Il appartient au thème. Exception durable |

Les objets de l’interface sont créés par l’injection de dépendances, déclarée dans `App.AddInterface` :

- `ViewModelFactory` crée ceux qui vivent moins longtemps que l’application : une base ouverte, une comparaison, des réglages d’affichage.
- `SavedDatabasesViewModel` coordonne les actions sur les bases enregistrées : ouvrir, ajouter, modifier, retirer. La fenêtre principale suit ses événements.
- `DatabaseListViewModel` lit les bases enregistrées et prépare leurs lignes, dans leur ordre d’affichage.
- Trois contrats affichent un dialogue sans connaître de fenêtre : `IMessageDialog` informe ou demande une confirmation, `IFileDialog` fait choisir un fichier et `IConnectionDialog` montre la page de connexion d’un module. `MessageDialog`, `FileDialog` et `ConnectionDialog` les implémentent dans `Views/DialogHost`. Chaque classe reçoit seulement ceux qu’elle utilise.
- `WorkspaceViewModel` ouvre la page d’une base, suit ses analyses et relie ses quatre parties. Aucune ne connaît la page : elles la préviennent par des événements. La vue se lie à la partie qui possède la valeur, par exemple `Options.Layout`.
  - `DiagramSelectionViewModel` contient les listes et ce que l’utilisateur y choisit : table, vue, procédure, fonction, perspective ou base entière.
  - `DiagramOptionsViewModel` contient la présentation, les colonnes, les types et les marques à montrer. Il lit et enregistre ces réglages.
  - `DiagramViewModel` reçoit une demande, `DiagramRequestViewModel`, et affiche la dernière dans son visualiseur. Après un échec, la page revient à la dernière demande réussie.
  - `FavoriteMarksViewModel` contient les colonnes favorites et leurs marques dans le diagramme.
- `TableListViewModel` contient la liste des tables, sa recherche et « Used by ».
- `StatusService` reçoit les textes de la barre d’état. La fenêtre principale les affiche.

### Infrastructure

Le nom d’un projet réunit le rôle de son contrat et la technologie utilisée, par exemple `PersistenceSqlite`, `SettingsJson` ou `TextProtectionDpapi`.

- **INF-001** — Un projet d’Infrastructure peut uniquement référencer Contracts.
- **INF-002** — Deux projets d’Infrastructure ne peuvent pas se référencer.
- **INF-003** — La racine de `PersistenceSqlite` contient uniquement les classes qui implémentent un contrat.

### Bootstrap

- **BST-001** — Bootstrap peut référencer Contracts, les autres projets de Domain et les projets d’Infrastructure.
- **BST-002** — Bootstrap ne peut référencer aucun projet d’Interface.

Le démarrage de l’application appartient à Bootstrap. Le critère : si une autre interface, par exemple Blazor, devait recopier un code de l’interface WPF, ce code est mal placé. Une interface garde l’enregistrement de ses écrans, son thème et sa fenêtre.

| Élément de Bootstrap | Rôle | Ce que fait l’interface |
| --- | --- | --- |
| `LibraryResolver.Register` | Indique à .NET les dossiers des DLL : `Managed/DezignBaillies`, `Managed/Nuget` et `Native` | L’appelle avant tout autre code |
| `Initialize` | Enregistre les services | L’appelle, puis enregistre ses écrans |
| `Start` | Prépare la base de l’application en arrière-plan et charge les modules | Attend les modules, puis affiche la fenêtre |
| `Bootstrap.targets` | Range les DLL dans ces dossiers, à la compilation et à la publication, copie `settings.json` et publie les modules | L’importe dans son projet |
| `settings.json` | Valeurs par défaut des paramètres | |

`Bootstrap.dll` reste à côté de l’exécutable : .NET la trouve donc seul, sans chemin dans le code.

### Publier l’application

Depuis `Code/DezignBaillies` :

```powershell
dotnet publish src/Interface/DezignBaillies -c Release -o <dossier vide>
```

Le dossier obtenu est complet et rangé comme la compilation. `Bootstrap.targets` applique aux deux les mêmes règles, puis publie chaque projet de `modules` dans `Modules/<module>`. Compiler l’application seule ne compile pas les modules. Une publication ne supprime pas les anciens fichiers du dossier : partir d’un dossier vide.

### Modules

- Chaque module charge ses propres dépendances. Il partage avec l’application le contrat `DezignBaillies.Contracts` (`Managed/DezignBaillies`) et uniquement les bibliothèques de `Managed/Nuget` autorisées par nom exact dans `ApprovedSharedModuleLibraries` du test `ModuleTests`. La liste de déploiement et de chargement dans `SharedModuleLibraries.props` doit correspondre à cette liste. Seule exception actuelle : `WinRT.Runtime`, car son enregistrement COM est unique dans le processus. Les DLL de WebView2 restent propres à chaque module.
- Un projet sous `modules/` peut uniquement référencer Contracts et les autres projets de son propre module.
- Un projet de module sans interface ne référence aucun projet WPF du module. Un projet WPF se reconnaît à la propriété `UseWPF`. C’est donc le projet WPF qui référence l’analyse, jamais l’inverse.
- Un projet WPF d’un module ne définit pas les paramètres de connexion et ne les convertit pas en JSON. Leur format appartient au projet d’analyse, qui peut servir à une interface sans WPF.

### Solution

- **SOL-001** — Aucun projet ne déclare de `struct`.

## Composition des services

Le projet qui contient l’implémentation détermine qui doit l’associer à son contrat.

| Règle   | Emplacement de l’implémentation | Responsable de l’enregistrement                         |
| ------- | ------------------------------- | ------------------------------------------------------- |
| CMP-001 | Interface                       | Le projet d’Interface qui contient cette implémentation |
| CMP-002 | Domain                          | Bootstrap                                               |
| CMP-003 | Infrastructure                  | Bootstrap                                               |

Pour lire et enregistrer les paramètres, les classes consommatrices demandent `DezignBaillies.Contracts.CrossCutting.ISettingsRepository`
dans leur constructeur. Bootstrap associe ce contrat à `SettingsJson.JsonSettingsRepository`.
L’interface WPF peut enregistrer sa propre fenêtre `MainWindow`. Elle ne peut
ni instancier ni enregistrer les services de paramètres.

Un contrat qui donne accès aux objets conservés se termine par `Repository`. Il ne dit pas où ils sont : base, fichier ou API. `IApplicationStorage`, qui prépare l’emplacement des données, et `ITextFileStorage`, qui écrit un fichier texte, gardent le suffixe `Storage`.

Bootstrap associe `IApplicationStorage`, `IDatabaseRepository` et `IDatabaseStructureRepository` au projet `PersistenceSqlite`, décrit dans [Base de données de l’application](Persistance.md), et `ITextFileStorage` et `IPathService` au projet `TextFiles`. L’interface passe par `IDatabaseService`, qui contrôle les noms.

## Analyse d’une base

Après l’enregistrement d’une nouvelle base, l’interface appelle `IDatabaseStructureService.GetStructureAsync` :

- La lecture par le module et l’enregistrement se font en arrière-plan. Un module peut donc travailler de façon synchrone sans bloquer l’interface.
- Les analyses s’exécutent une par une, dans l’ordre des ajouts. L’échec de l’une n’empêche pas la suivante.
- `AnalysisService` affiche l’avancement dans la barre de statut et n’analyse jamais deux fois la même base en même temps. Son événement `Completed` donne le résultat, quelle que soit la page affichée.
- À la fin d’une analyse, la fenêtre principale actualise la liste. En cas d’échec, un message donne la raison. La structure, la date et le diagramme précédents restent.
- La fermeture de l’application arrête l’analyse. Aucune structure partielle n’est enregistrée.

La page d’accueil affiche la base analysée le plus récemment en premier. Viennent ensuite les bases analysées sans date connue, puis celles jamais analysées. `DatabaseListViewModel` contient ce tri. `DatabaseAdapter` écrit la date en heure locale, au format régional de Windows.

## Affichage d’un diagramme

Un clic sur une base, dans la page d’accueil, ouvre `DatabasePage` : la barre de la base, avec un onglet texte par outil, le retour, la date de lecture et **Structure**. Chaque outil est une page dans son onglet, avec sa barre et ses panneaux. **Diagram** (`DiagramPage`) est le premier, [**Documentation**](#documentation-dune-base) (`DocumentationPage`) le second. Si la base est analysée, `WorkspaceViewModel` charge d’abord sa structure avec `IDatabaseStructureService`, puis appelle `IDatabaseDiagramService.OpenAsync` :

- Si `IDefaultDisplayService.IsLargeAsync` répond oui, rien n’est généré avant que l’utilisateur choisisse une table ou la base entière.
- Le service reçoit une structure et appelle le générateur en arrière-plan.
- Le panneau de gauche liste les objets de la base par type. `ObjectListViewModel` hérite de `SectionListViewModel`, comme la liste des différences de la comparaison, et `SectionList` affiche les deux : une seule section ouverte, les autres titres visibles, et une recherche qui ouvre toutes les sections. Seules les lignes visibles sont créées. Pour une table, `IDiagramContentService.GetContent` crée une structure réduite : cette table, ses voisines et les clés étrangères entre elles. Le générateur la dessine comme une base entière.
- `ITableExploration` décrit le chemin suivi : tables de départ, puis tables dépliées une à une par un clic dans le diagramme. `Toggle` déplie ou replie une table. Une table choisie dans le panneau est une table de départ déjà dépliée. Après une analyse, `Renew` retrouve les mêmes tables par schéma et nom. Une perspective est une exploration qui part de plusieurs tables, sans les déplier. Pendant son édition, ses tables sont dans `KeptTables` : elles restent visibles quel que soit le départ.
- `PanelsViewModel` partage la largeur de la page entre les tables, le diagramme et le SQL. Les deux panneaux utilisent la même classe `PanelViewModel` et les mêmes styles (`Theming/Styles/Panels.xaml`). `TextViewer` affiche un texte en lecture seule avec AvalonEdit (licence MIT, sans dépendance). `ScriptEditor` en hérite pour modifier un script. Rien d’autre que les contrôles de `Views/Controls` ne connaît cet éditeur.
- `ObjectContentViewModel` contient le panneau de droite : l’onglet **SQL** d’une table, d’une vue, d’une procédure ou d’une fonction, et l’onglet **Data** d’une table ou d’une vue. La requête part seulement quand l’onglet **Data** est visible. `FirstRowsViewModel` garde les lignes : un changement de table annule la requête précédente, et seule la dernière compte. Quand le panneau est agrandi, le diagramme est masqué, car le navigateur WebView2 passerait au-dessus.
- `SqlHighlighting` traduit pour AvalonEdit la syntaxe donnée par une contribution (`ISqlSyntax`). Ses couleurs sont dans `DesignSystem`, sous les noms `CodeKeyword`, `CodeType`, `CodeText`, `CodeComment`, `CodeNumber` et `CodeVariable`.
- `IView`, `IProcedure` et `IFunction` héritent de `IDependentObject`. `Dependencies` contient les tables, les vues, les procédures et les fonctions utilisées directement, ou `null` si elles sont inconnues. `DependenciesError` dit alors pourquoi, sauf si l’analyse est plus ancienne que cette information. `IObjectDependencyService.FindTables` parcourt ces objets jusqu’aux tables, même si elles forment un cycle. Seul le module qui analyse la base remplit ces listes : `FindTables` ne lit aucun SQL et ne connaît aucun moteur. `FindTableUsages` suit les mêmes liens pour donner ce qui utilise chaque table : le résultat est calculé une fois par structure chargée, jamais enregistré. Les groupes **Views**, **Procedures** et **Functions** partagent `DependentListViewModel`.
- `IDisplayModelService` donne les modèles d’affichage qu’une base peut utiliser. Un modèle contient les perspectives, les favoris et l’aspect des diagrammes, et plusieurs bases du même type peuvent le partager. `DisplaySettingsViewModel` contient le choix fait dans la fenêtre de connexion.
- `IPerspectiveService` contient les règles d’une perspective : nom unique dans son modèle, au moins une table. `PerspectivesViewModel` contient l’état du bloc **My perspectives**, toujours visible sous les objets.
- La structure reste en mémoire tant que la page est ouverte. Choisir une table ne relit donc pas la base de l’application.
- Il transmet ensuite le diagramme à une contribution de visualisation du même format. Elle renvoie un objet, que le service ne connaît pas.
- S’il existe plusieurs générateurs ou visualiseurs, le premier par ordre de libellé est utilisé.
- `DiagramPage` affiche cet objet. En quittant la page, elle le libère s’il implémente `IDisposable`.
- Le bouton **Structure** de la barre de la base relance l’analyse. Le diagramme affiché reste utilisable, puis `WorkspaceViewModel` le remplace. Un résultat qui arrive après la fermeture de la page est enregistré, mais pas affiché.
- Le service renvoie un `IDatabaseDiagram` : le texte du diagramme, son format, son extension de fichier et l’objet qui l’affiche.
- Le bouton **Save** enregistre le texte du diagramme affiché, sans le générer de nouveau. Le nom proposé réunit le nom de la base, celui de la table choisie et l’extension déclarée par le module du générateur. L’application ne connaît donc aucun format.
- `ITextFileStorage`, dans le projet `TextFiles`, écrit un texte dans un fichier, avec l’encodage demandé. Si l’écriture échoue, un fichier existant reste intact. Il ne crée aucun dossier. `DiagramService` demande de l’UTF-8 sans BOM. Pour un script SQL, l’encodage vient du module (`ISqlSyntax.ScriptEncoding`).
- `IPathService`, dans le même projet, dit si un fichier ou un dossier existe, et si un dossier contient quelque chose. L’export et l’emplacement de la base de l’application dans **Settings** l’utilisent.
- `DiagramService` affiche l’avancement dans la barre de statut. En cas d’échec, un message donne la raison.

Bootstrap enregistre aussi le chargement des modules : `IModuleProvider`, `IContributionCatalog` et `CatalogService`. Il fournit à `FileModuleProvider` la création des contributions par injection de dépendances. L’interface lit dans le catalogue les contributions et l’état de chargement des modules, sans connaître les modules concrets.

## Vocabulaire

Un mot désigne une seule notion, et une notion n’a qu’un mot, dans le code, à l’écran, dans les scripts et dans la documentation. Le glossaire est commencé, il n’est pas complet.

| Mot | Définition |
| --- | --- |
| `Column` | Colonne d’une table ou d’une vue. Jamais « Field », qui reste le mot d’une zone de saisie. |
| `DatabaseObjectType` | Ce qu’est un objet de la base : table, colonne, clé primaire, vue… Une valeur de `DatabaseObjectTypeEnum`. |
| `OwnerType` | Le type de l’objet qui en contient un autre, par exemple la table d’une colonne. Vide pour une table. |

- Le mot standard des bases de données prévaut sur toute préférence.
- Un mot ou une notion d’un seul produit reste dans son module. Le reste de l’application l’affiche sans le connaître.

## Documentation d’une base

`IDatabaseDocumentation` est un objet du domaine qui ne contient que des faits : le nom et le type de la base, la date de l’analyse, sa structure, et ce que cette structure implique (clés étrangères qui référencent chaque table, objets qui l’utilisent, colonnes uniques, objets dont les tables ne sont pas toutes connues). Il ne contient pas les réglages de connexion. `DatabaseDocumentationService` le crée. Il décrit toujours la base entière, jamais une perspective.

Chaque côté a son adaptateur et ses DTO. Ils écrivent les textes, donc l’écran et les fichiers peuvent changer séparément.

- **Écran** : `DocumentationAdapter` crée `DocumentationDto`, avec une fiche (`DocumentedObjectDto`) par objet. `DocumentedObjectAdapter` écrit les textes d’une fiche. `DocumentationViewModel` ne les demande qu’à la première ouverture de l’onglet, puis après chaque analyse. L’objet affiché est retrouvé par son type et son nom.
- **Export** : `IExportService.ExportAsync` reçoit un objet du domaine, un format et le chemin d’un fichier ou d’un dossier. Il rend `true` si l’objet est enregistré, et `false` si aucun export n’existe pour ce type d’objet dans ce format. Un échec d’écriture est une exception. Le contrat ne définit rien d’autre.
- Le projet d’Infrastructure `ExportToFile` réalise ce contrat. `ExportService` cherche, parmi ses `IExport<T>` internes, celui du type d’objet et du format. Le dossier `Documentation` a un sous-dossier par format, avec l’adaptateur, les DTO et l’écriture du format. `Html` crée un seul fichier, sans aucun accès réseau. `Markdown` crée dans le dossier demandé un index et un fichier par objet. Les formats ne se connaissent pas. Ils partagent seulement les textes de `DocumentationText` et `ObjectText`, et protègent tous les textes de la base.
- Chaque format met son contenu dans un `Stream`, donc un format binaire est possible. `FileWriter`, commun à tous les exports, enregistre ce `Stream` et crée le dossier s’il manque. Si l’écriture échoue, un fichier existant reste intact.
- Les objets propres à un type de base (`ISpecificDatabaseObject` : séquences, types, extensions…) ont chacun leur chapitre après les autres, avec le titre et les propriétés donnés par le module. Ce que l’analyse ne connaît pas est écrit, par exemple les paramètres des fonctions.
- Pour exporter un autre objet du domaine, créer dans `ExportToFile` une classe `IExport<T>` par format et l’ajouter à la liste de `ExportService`. Un nouveau format demande aussi une valeur dans `ExportFormatEnum` et une ligne dans `ExportFormatAdapter`, qui donne à l’écran le libellé du menu et l’extension.
- `DocumentationService` demande une confirmation si le fichier existe ou si le dossier n’est pas vide, lance l’export et affiche le résultat. La fenêtre de Windows ne pose pas la question pour cet export, pour ne pas la poser deux fois. Aucun autre fichier n’est modifié ni supprimé.
