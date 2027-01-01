# Description et chargement des modules

Un module ajoute des fonctionnalités à l’application sans modifier son code. Il regroupe une ou plusieurs **contributions**, de même type ou de types différents. Le module lui-même n’a pas de type : seules ses contributions comptent.

## Types de contributions

L’énumération `ContributionTypeEnum` définit les types reconnus. Chaque type correspond à un contrat du projet `DezignBaillies.Contracts`.

| Type | Contrat | Rôle | Exemples |
|---|---|---|---|
| `DatabaseAnalysis` | `IDatabaseAnalysis` | Se connecter à une base et la transformer en modèle du domaine. La page et le test de connexion en font partie. | SQLite, SQL Server, Oracle |
| `DiagramGeneration` | `IDiagramGeneration` | Transformer le modèle du domaine en diagramme, sous forme de texte. | Draw.io, Mermaid |
| `DiagramVisualization` | `IDiagramVisualization` | Afficher un diagramme déjà généré. | Draw.io, Mermaid |
| `SqlSyntax` | `ISqlSyntax` | Décrire un dialecte SQL, vérifier un script, écrire un script ou une requête. | SQLite, Transact-SQL |
| `SqlExecution` | `ISqlExecution` | Exécuter une requête de lecture dans une base. | SQLite, SQL Server |

Le modèle du domaine est le pivot : l’analyse le produit et la génération le lit. Chaque contribution peut donc être remplacée sans toucher aux autres.

## Déclaration dans `module.json`

Le fichier `module.json` décrit le module et ses contributions. Il se trouve dans le même dossier que les DLL du module.

```json
{
  "name": "SQLite 3.x",
  "version": "1.0.0",
  "author": "Alamasonthe",
  "description": "Extracts database schemas from SQLite.",
  "contributions": [
    {
      "id": "sqlite.database-analysis",
      "type": "DatabaseAnalysis",
      "dialect": "sqlite",
      "label": "SQLite",
      "description": "Reads tables, columns, primary keys and foreign keys.",
      "entryPoints": [
        {
          "interface": "Wpf",
          "assembly": "SQLiteWPF.dll",
          "className": "SQLiteWPF.DatabaseAnalysis"
        }
      ],
      "active": true
    },
    {
      "id": "sqlite.sql-syntax",
      "type": "SqlSyntax",
      "dialect": "sqlite",
      "label": "SQLite syntax",
      "description": "Describes the words, strings, comments and names of the SQL texts.",
      "entryPoints": [
        {
          "assembly": "SQLite.dll",
          "className": "SQLite.SqlSyntax"
        }
      ],
      "active": true
    }
  ]
}
```

| Champ d’une contribution | Obligatoire | Règle |
|---|---|---|
| `id` | Oui | Unique dans toute l’application. Il sert de clé dans le catalogue. |
| `type` | Oui | Nom exact d’une valeur de `ContributionTypeEnum`. |
| `format` | Pour `DiagramGeneration` et `DiagramVisualization` | Format du diagramme produit ou affiché, en minuscules, par exemple `drawio`. |
| `fileExtension` | Pour `DiagramGeneration` | Extension des fichiers de ce format, sans point, en lettres et chiffres. Elle peut différer du format, par exemple `mmd` pour Mermaid. |
| `dialect` | Pour `SqlSyntax`. Conseillé pour `DatabaseAnalysis` et `SqlExecution` | Dialecte SQL, en minuscules, par exemple `sqlite` ou `tsql`. |
| `label`, `description` | Oui | Textes en anglais, affichés dans l’application. |
| `entryPoints` | Oui | Un point d’entrée par type d’interface pris en charge. |
| `active` | Non | Seules les contributions dont la valeur est `true` sont chargées. |

Le module doit indiquer `name`, `version` et `contributions`. Les champs `author` et `description` sont facultatifs.

| Champ d’un point d’entrée | Obligatoire | Règle |
|---|---|---|
| `interface` | Non | Nom exact d’une valeur de `InterfaceTypeEnum`. Sans ce champ, le point d’entrée n’a pas d’interface et convient à toutes les applications. |
| `assembly` | Oui | Nom de la DLL, sans chemin. |
| `className` | Oui | Nom complet de la classe, qui implémente le contrat du type de la contribution. |

## Point d’entrée et type d’interface

L’application déclare une seule fois son type d’interface, au démarrage : `services.Initialize(InterfaceTypeEnum.Wpf)`. Il est porté par le singleton `IInterfaceContext`.

Au chargement, chaque contribution est créée avec un seul point d’entrée, choisi dans cet ordre :

1. Le point d’entrée du type d’interface de l’application.
2. Sinon, le point d’entrée sans interface.
3. Sinon, la contribution est **incompatible**. Ce n’est pas une erreur : ses DLL ne sont pas ouvertes, elle n’entre pas dans le catalogue et la page **Modules** affiche « Not compatible ».

Le point d’entrée organise librement l’intérieur du module : analyse, pages, autres projets. L’application ne voit que le contrat de la contribution, par exemple `IDatabaseAnalysis`.

### Organisation des projets d’un module

| Projet | Contenu | Références |
|---|---|---|
| `SQLite` | Analyse, format des paramètres et syntaxe SQL, sans interface. | Contracts |
| `SQLiteWPF` | Pages WPF et point d’entrée WPF. | Contracts, `SQLite` |

Le point d’entrée se trouve hors du projet d’analyse pour deux raisons :

- L’analyse peut servir à une application sans WPF. Elle implémente elle aussi `IDatabaseAnalysis`, avec `null` à la place des pages.
- Un seul projet ne peut pas référencer des technologies de plateformes incompatibles, par exemple WPF et Android.

`SQLiteWPF.DatabaseAnalysis` crée l’analyse, lui transmet les appels sans interface et ajoute les pages. Pour prendre en charge une autre technologie, il faut une valeur dans `InterfaceTypeEnum`, un projet avec son point d’entrée et une ligne dans `module.json`. L’analyse et l’identifiant de la contribution ne changent pas.

## Dialecte SQL

Une contribution `SqlSyntax` décrit un dialecte SQL. Ses données servent à colorer les textes : mots-clés, types, fonctions, délimiteurs des textes, des commentaires et des noms, débuts des variables. Elle a aussi deux méthodes, `Check` et `WriteMigration`, décrites dans [Comparaison de deux bases](Comparaison.md#script-de-migration). Un module qui ne sait pas faire l’une d’elles renvoie `null`. Aujourd’hui, SQL Server répond aux deux, PostgreSQL et SQLite seulement à `WriteMigration`. `WriteTableCreation` et `WriteFirstRowsQuery` sont décrites dans [Données d’une table](#données-dune-table). `ScriptEncoding` donne l’encodage des fichiers de script. Elle ne dépend d’aucun éditeur, n’a pas d’interface et n’a pas de page de réglages.

Le champ `dialect` relie l’analyse d’une base à cette syntaxe, comme `format` relie un générateur à un visualiseur. La syntaxe peut donc venir d’un autre module que l’analyse, et servir à plusieurs types de bases.

`ISqlSyntaxService` cherche la syntaxe d’une base, à partir du dialecte de sa contribution d’analyse :

- Si plusieurs syntaxes ont le même dialecte, la première par ordre de libellé est utilisée, comme pour les visualiseurs.
- Si l’analyse n’a pas de dialecte, ou si aucune syntaxe ne lui correspond, le texte s’affiche sans couleur. La base reste utilisable.
- Le dialecte est lu dans `module.json`, pas dans la base enregistrée. Une base déjà enregistrée n’a donc pas besoin d’une nouvelle analyse.

Les listes de mots de `SqlSyntax.cs` viennent des documentations officielles, lues le 29 décembre 2026 :

- SQL Server : [mots réservés](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/reserved-keywords-transact-sql), [types](https://learn.microsoft.com/en-us/sql/t-sql/data-types/data-types-transact-sql), [synonymes des types](https://learn.microsoft.com/en-us/sql/t-sql/data-types/data-type-synonyms-transact-sql), [fonctions](https://learn.microsoft.com/en-us/sql/t-sql/functions/functions), [options SET](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-statements-transact-sql) et [commentaires imbriqués](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/slash-star-comment-transact-sql). Les mots des clauses viennent des pages des instructions, par exemple [CREATE VIEW](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-view-transact-sql) et [FROM](https://learn.microsoft.com/en-us/sql/t-sql/queries/from-transact-sql).
- SQLite : [mots-clés](https://www.sqlite.org/lang_keywords.html), [types](https://www.sqlite.org/datatype3.html), [paramètres et textes](https://www.sqlite.org/lang_expr.html), et les fonctions [de base](https://www.sqlite.org/lang_corefunc.html), [d’agrégation](https://www.sqlite.org/lang_aggfunc.html), [de date](https://www.sqlite.org/lang_datefunc.html), [mathématiques](https://www.sqlite.org/lang_mathfunc.html), [de fenêtre](https://www.sqlite.org/windowfunctions.html) et [JSON](https://www.sqlite.org/json1.html).
- PostgreSQL 19 : [mots-clés](https://www.postgresql.org/docs/19/sql-keywords-appendix.html), [types](https://www.postgresql.org/docs/19/datatype.html), [pseudo-types](https://www.postgresql.org/docs/19/datatype-pseudo.html), [fonctions](https://www.postgresql.org/docs/19/functions.html), [PL/pgSQL](https://www.postgresql.org/docs/19/plpgsql.html) et [textes, noms et commentaires](https://www.postgresql.org/docs/19/sql-syntax-lexical.html). Les fonctions d’administration du serveur sont laissées de côté.

Un délimiteur a trois options, utiles surtout à PostgreSQL :

- `EscapeCharacter` : le caractère qui annule le sens du suivant, comme dans `E'It\'s'`.
- `IsTagged` : un nom peut se trouver dans le délimiteur, comme dans `$q$ texte $q$`.
- `SqlSpanEnum.Code` : le contenu est du code, donc coloré normalement. PostgreSQL renvoie ainsi le corps d’une fonction, entre deux `$function$`.

L’éditeur lit chaque ligne seule. Il ne compare donc pas le nom de début avec celui de fin : dans `$a$ x $b$ y $a$`, le texte s’arrête à `$b$`. Ce cas est rare et ne change que les couleurs.

## Chargement au démarrage

Le chargement est identique pour tous les types de contributions.

```mermaid
flowchart TB
    A["FileModuleProvider lit les fichiers module.json"] --> B["Il choisit le point d’entrée et crée les contributions actives"]
    B --> C["CatalogService vérifie chaque contribution"]
    C -->|Fonctionnelle| D["IFeatureCatalog"]
    C -->|En erreur| E["Contribution écartée avec sa raison"]
    B -->|Incompatible| F
    D --> F["IModuleLoadReport"]
    E --> F
    F --> G["Page Modules"]
```

- Les fichiers `module.json` sont cherchés dans le dossier `Modules` de l’application et dans ses sous-dossiers, puis lus par ordre de chemin.
- Chaque module possède son propre contexte de chargement. Il partage avec l’application `DezignBaillies.Contracts` dans `Managed/DezignBaillies` et les seules exceptions autorisées dans [les règles des modules](Architecture.md#modules). Aujourd’hui, `WinRT.Runtime.dll` est déployée une seule fois dans `Managed/Nuget` pour que les visualiseurs utilisent le même enregistrement COM. Les modules restent chargés jusqu’à la fermeture de l’application.
- Chaque contribution est créée une fois au démarrage, puis partagée. Son constructeur peut demander les services enregistrés par Bootstrap, par exemple `IEntityFactory`.

## Règles de rejet

Une contribution en erreur est écartée seule. Les autres contributions du module restent disponibles. Elle est écartée dans les cas suivants :

- Son type ou un type d’interface est inconnu.
- La liste de ses points d’entrée est vide, ou contient deux fois le même type d’interface.
- Son identifiant, son libellé ou sa description manque.
- Elle génère ou affiche un diagramme sans indiquer son `format`.
- Elle génère un diagramme sans `fileExtension` valide.
- Elle décrit une syntaxe sans indiquer son `dialect`.
- Sa DLL ou sa classe est introuvable, ou sa création échoue.
- Sa classe n’implémente pas le contrat de son type.
- Son identifiant est déjà utilisé. La première contribution chargée est gardée.

Le module entier est écarté dans les cas suivants :

- Son fichier `module.json` est illisible, ou la liste `contributions` est absente.
- Son nom ou sa version manque.
- Aucune de ses contributions n’est fonctionnelle. S’il n’a que des contributions incompatibles, il est affiché « Not compatible » et non en erreur.

Les autres modules continuent de se charger. Chaque rejet est écrit dans le journal et affiché dans la page **Modules**.

## Données d’une table

Le panneau de droite montre le SQL d’une table et ses 100 premières lignes. Deux contributions y participent :

- `SqlSyntax` écrit. `WriteTableCreation` donne le script de création de la table seule, avec les mêmes classes que la migration. Ce que le script ne fait pas, par exemple les triggers, y est écrit en commentaire (`NOT DONE`). `WriteFirstRowsQuery` donne la requête, avec `TOP` ou `LIMIT`. Un module qui ne sait pas le faire renvoie `null`.
- `SqlExecution` exécute. `ReadAsync` reçoit les paramètres de connexion et la requête, et renvoie des textes prêts à afficher (`IQueryResult`).

`ISqlExecutionService` cherche la contribution dans le module de l’analyse, avec le même dialecte, car seul ce module sait lire les paramètres de connexion.

- **Lecture seule.** L’application n’exécute que les requêtes de `WriteFirstRowsQuery`. SQLite ouvre le fichier en lecture seule et PostgreSQL utilise une transaction `READ ONLY`. SQL Server n’a pas d’équivalent.
- **Limites.** 100 lignes, 1 000 caractères par valeur, 30 secondes pour la requête, sans compter la connexion. Un binaire est remplacé par sa taille. Les limites sont dans `SqlExecutionService`.
- **Confidentialité.** Les lignes restent en mémoire. Elles ne vont ni dans la base de l’application ni dans le journal. Un message du moteur peut contenir une valeur de la base, donc le module ne le répète pas : il donne une phrase simple et le numéro de l’erreur.
- **`NULL`.** `null` représente `NULL`. Un texte vide reste un texte vide.

## Utilisation du catalogue

`IFeatureCatalog` contient uniquement des contributions fonctionnelles, rangées par type dans `DatabaseAnalyses`, `DiagramGenerators`, `DiagramViewers`, `SqlSyntaxes` et `SqlExecutions`. La clé est toujours l’identifiant de la contribution.

L’application choisit ensuite le type dont elle a besoin. Elle passe par `IDatabaseAnalysisService`, `IDiagramGenerationService` ou `IDiagramVisualizationService`, en indiquant l’identifiant de la contribution. `ISqlSyntaxService` et `ISqlExecutionService` reçoivent la base et trouvent eux-mêmes la contribution.

## Réglages des diagrammes

Les réglages appartiennent au format du diagramme, pas au module. Plusieurs moteurs peuvent ainsi produire le même format en partageant les mêmes réglages. Le nom d’un module indique donc aussi son moteur, par exemple `DrawIOMsagl`.

La section du fichier `settings.json` porte le nom du format. `DiagramGenerationService` la lit avec `ISettingsStorage`, puis la transmet telle quelle à `GenerateDiagramAsync`. Sans section, il transmet `{}`. Seul le générateur en comprend le contenu.

Section `drawio` :

| Réglage | Valeurs | Par défaut | Rôle |
|---|---|---|---|
| `TableSpacing` | De `20` à `1000` pixels | `80` | Distance entre les tables. |
| `LinkStyle` | `Orthogonal`, `Straight`, `Curved` | `Orthogonal` | Tracé des liens. |
| `RoundedCorners` | `true`, `false` | `true` | Arrondit les angles des liens. |
| `LineJumps` | `Arc`, `Gap`, `Sharp`, `None` | `Arc` | Passage d’un lien au-dessus d’un autre. |

Les valeurs par défaut se trouvent dans `src/Bootstrap/settings.json`. Celles de l’utilisateur les remplacent une par une.

Une valeur absente garde sa valeur par défaut. Une valeur invalide fait échouer la génération, avec un message qui nomme le réglage.

## Options communes aux formats

`GenerateDiagramAsync` reçoit aussi `IDiagramOptions`, les choix faits dans la barre d’action. Ils valent pour tous les formats, contrairement aux réglages. Un générateur ignore ceux qu’il ne sait pas appliquer.

| Option | Effet |
|---|---|
| `Layout` | `Vertical` : une colonne de tables par rang. `Horizontal` : une colonne trop haute est répartie sur plusieurs, pour remplir un écran 16:9. |
| `ShowTypes` | Affiche ou masque le type des colonnes. |
| `Marks` | Sortes de marques à montrer. Garde une place au bout de chaque ligne pour chacune. Le générateur ne dessine pas les marques. |

Les colonnes à montrer ne sont pas une option du générateur. `IDiagramContentService.GetContent` les choisit avec `ColumnDisplayEnum`, et le générateur reçoit des tables qui ne contiennent que ces colonnes. Ce choix vaut donc pour tous les formats. Une clé étrangère garde ses colonnes même si elles ne sont pas montrées : le générateur dessine toujours son lien, alors accroché à la table. `DrawIOMsagl` sépare ces liens sur le côté de la table, qui grandit s’il y en a beaucoup.

`DatabaseDiagramService` donne leurs valeurs de départ, lues dans les paramètres de l’application.

## Clic sur une table

Le générateur écrit dans le diagramme l’identifiant de chaque table, reçu dans `tableIds`. Une table garde le même identifiant dans tous les diagrammes d’une base, jusqu’à la prochaine analyse.

Un visualiseur peut aussi implémenter `IExplorableViewer`. Cette partie est facultative : sans elle, on explore avec le panneau de gauche.

| Membre | Rôle |
|---|---|
| `ClickableTables` | Identifiants des tables qui réagissent à un clic. |
| `TableClicked` | Donne l’identifiant de la table cliquée. |
| `SelectedTables` | Tables choisies pendant l’édition d’une perspective : elles sont entourées et chaque table peut être glissée. Vide (`null`) le reste du temps. |
| `TableDragged` | Donne l’identifiant de la table que l’utilisateur commence à glisser. L’application continue le glisser-déposer. |
| `Show` | Remplace le diagramme sans changer le zoom. La table donnée reste en place. Si elle est nouvelle ou retirée, une table au centre reste en place, et la vue ne bouge que pour montrer la nouvelle. |

## Marques des colonnes

Le générateur écrit aussi l’identifiant de chaque colonne, reçu dans `columnIds`. Un visualiseur peut alors implémenter `IMarkableViewer`. Cette partie est facultative et indépendante de `IExplorableViewer` : sans elle, les boutons des marques sont désactivés.

| Membre | Rôle |
|---|---|
| `ColumnMarks` | Pour chaque sorte de marque à montrer, les colonnes qui en ont une, et si chacune est marquée. Vide quand les marques sont masquées. |
| `MarkClicked` | Donne la sorte et la colonne de la marque cliquée. L’application enregistre le choix, puis redonne `ColumnMarks`. |

`ColumnMarkEnum` contient `Favorite`, une étoile, et `PerspectiveFavorite`, un marque-page. Les marques se placent en partant du bout de la ligne, dans l’ordre reçu. Elles appartiennent au visualiseur : elles ne sont jamais dans le fichier écrit par **Save**.

## Module DrawIOMsagl

Ce module produit le format `drawio`. Il place les tables et trace les liens avec [MSAGL](https://github.com/microsoft/automatic-graph-layout), une bibliothèque de Microsoft qui calcule des positions sans rien dessiner. Chaque classe a un rôle :

| Classe | Rôle |
|---|---|
| `DiagramGeneration` | Point d’entrée : enchaîne les étapes. |
| `DrawIOSettings` | Lit et contrôle les réglages. |
| `TableBox`, `TableLink` | Rectangle d’une table et ligne d’une clé étrangère. |
| `TablePlacement` | Place les tables. |
| `ColumnSpreading` | Répartit les colonnes trop hautes avec `Horizontal`. |
| `LinkRouting` | Fait passer les liens autour des tables. |
| `DrawIOWriter` | Écrit le fichier. |

- Les tables liées vont de gauche à droite, de la table référencée vers celle qui la référence. Les tables sans lien sont rangées en dessous.
- Un lien est une flèche, de la colonne référencée vers la clé étrangère. Une clé étrangère composite a un seul lien, sur sa première paire de colonnes.
- Avec `Orthogonal`, les liens contournent les tables. Avec `Curved`, l’arrondi peut mordre sur une table. Avec `Straight`, les liens vont tout droit et peuvent traverser des tables.
- Le nom du schéma apparaît seulement si plusieurs schémas ont des tables. Les vues et les procédures ne sont pas dessinées.
- La même structure donne toujours le même fichier.

## Module DrawIOWPF

Ce module affiche le format `drawio` avec le visualiseur officiel de draw.io, dans un navigateur intégré (WebView2). Le diagramme est en lecture seule, avec zoom et déplacement.

| Élément | Rôle |
|---|---|
| `DiagramVisualization` | Point d’entrée : crée le visualiseur. |
| `DiagramViewer` | Contrôle WPF qui contient le navigateur, ou le message d’erreur. |
| `PageTheme` | Transmet à la page les couleurs de l’application. |
| `OfflineBrowser` | Prépare le navigateur et limite la page aux fichiers du module. |
| `Web` | Page affichée : dessine le diagramme et gère le zoom. |

- **Visualiseur officiel.** `Web/drawio/viewer-static.min.js` vient de [jgraph/drawio](https://github.com/jgraph/drawio), version 33.0.9, sous licence Apache 2.0. Pour le mettre à jour, remplacer ce fichier et `LICENSE` par ceux d’une autre version, sans les modifier.
- **Hors ligne.** La page ne peut charger que les fichiers du module. Les autres adresses, les nouvelles fenêtres et les téléchargements sont bloqués. WebView2 peut toutefois contacter Microsoft de lui-même, en dehors de la page.
- **Données.** Le diagramme est transmis comme du texte. Un nom de table contenant du code est affiché, jamais exécuté.
- **Prérequis.** Le runtime Microsoft Edge WebView2 doit être installé. Ses fichiers de travail sont dans `%LocalAppData%\DezignBaillies\DrawIOWPF`.
- **Clic.** La page n’envoie que l’identifiant d’une table annoncée comme cliquable, et le module le vérifie. Un clic est reconnu si la souris bouge de 4 pixels au plus. Les cadres appartiennent à la page, jamais au fichier.
- **Glisser.** La page signale seulement la table, puis WPF prend la suite. Rien ne peut être déposé dans la page.
- **Grandes bases.** Chaque diagramme est dessiné une seule fois. Le zoom et le déplacement changent seulement la partie visible.
- **Thème.** La page reprend le fond, le texte et la bordure de l’application (`App.Background`, `App.Text`, `App.Border`), même si le thème change pendant l’affichage. Si le fond est plus foncé que le texte, draw.io adapte les couleurs du diagramme au mode sombre. Le fichier `.drawio` reste le même pour tous les thèmes.

## Page de connexion

Le bouton **New connection** de la page d’accueil liste les contributions `DatabaseAnalysis` du catalogue, donc compatibles avec l’application. Le choix d’une contribution ouvre la page renvoyée par `GetConnectionPage`.

La page appartient entièrement au module :

- Elle contient la saisie des paramètres, le nom de la base et le bouton de test.
- Sa ressource `DialogActions` fournit les boutons du bas de la fenêtre.
- **Connect** reste désactivé tant que les valeurs saisies n’ont pas été testées avec succès, ou que le nom est vide ou déjà utilisé. Changer le nom n’annule pas un test réussi.
- Elle implémente `IConnectionPage`, dont `GetConnectionSettingsJson` renvoie les paramètres saisis et `GetDatabaseName` le nom choisi.
- Elle ne définit pas le format des paramètres et ne les convertit pas elle-même en JSON. Ce format appartient au projet d’analyse du module (`SQLite`), jamais à son projet d’interface (`SQLiteWPF`).

À l’ouverture, la page reçoit les paramètres de la connexion, vides pour une nouvelle connexion. À la sortie par **Connect**, l’application copie ces paramètres dans ses `IConnectionSettings`. **Cancel**, la croix et un clic en dehors de la fenêtre n’y changent rien.

### Nom de la base

La page reçoit aussi `IDatabaseNaming`, qui contient les règles communes à tous les modules :

- `Propose` renvoie le premier nom libre : `MaDb`, puis `MaDb-2`, `MaDb-3` et ainsi de suite.
- `GetError` indique pourquoi un nom est refusé, ou renvoie `null` s’il est utilisable.
- `CurrentName` contient le nom actuel lorsque l’utilisateur modifie une base enregistrée, et `null` pour une nouvelle base. Ce nom est accepté par `GetError`.

Le module choisit seulement le nom de départ, car lui seul comprend ses paramètres. Pour SQLite, c’est le nom du fichier sans son extension. Pour SQL Server et PostgreSQL, c’est le nom de la base. La proposition suit le fichier choisi tant que l’utilisateur n’a pas saisi son propre nom.

Après **Connect**, l’application vérifie encore le nom, puis enregistre la base et sa connexion dans la [base de données de l’application](Persistance.md).

### Modification d’une connexion enregistrée

Le crayon d’une base rouvre la même page avec ses paramètres. Quand `CurrentName` est renseigné, la page doit :

- afficher ce nom et les paramètres reçus, et nommer son bouton **Save** au lieu de **Connect** ;
- accepter **Save** sans test tant que les paramètres sont ceux qui étaient enregistrés, pour permettre de renommer une base dont le serveur est arrêté ;
- demander un test dès qu’un paramètre change ;
- montrer un mot de passe enregistré seulement sous forme de points. S’il n’est pas modifié, il est conservé.

Si les paramètres enregistrés sont illisibles, la page reçoit des paramètres vides et l’utilisateur les saisit de nouveau. Le type de base ne peut pas changer. L’analyse, les perspectives et les favoris sont conservés, et aucune analyse n’est lancée. La modification et le retrait sont refusés pendant l’analyse de cette base.

## Extraction de la structure

L’application appelle ensuite `ExtractStructureAsync` en arrière-plan, hors du thread de l’interface. Le module ne doit donc y manipuler aucune page.

Une exception fait échouer l’analyse et son message est affiché à l’utilisateur. Un détail inutilisable ne doit pas faire perdre le reste : le module l’ignore et l’écrit dans le journal avec `ILogger`, reçu dans le constructeur de son point d’entrée. SQLite accepte par exemple une clé étrangère vers une table absente ; le module SQLite ignore ce lien et conserve la table.

### Index, contraintes et triggers

Le module remplit aussi `Indexes`, `UniqueConstraints`, `CheckConstraints` et `Triggers`, ainsi que les détails des colonnes et des clés étrangères. Ces classes contiennent seulement ce qui est commun aux trois moteurs. La règle est expliquée dans [Base de données de l’application](Persistance.md#objets-communs-et-objets-propres-à-un-moteur).

- **État de la lecture.** Le module ajoute une ligne à `IDatabaseStructure.Readings` pour chaque sorte d’objet. Si un texte est illisible ou caché, l’état est `Partial` ou `NotRead`, avec une raison en anglais. Une sorte oubliée par le module devient `NotRead`.
- **Index d’une clé ou d’une contrainte.** Le module ne le met pas dans `Indexes`.
- **Colonne ou expression.** `IIndexColumn.Column` vaut `null` pour une expression. `Expression` contient son texte, si le moteur le donne.
- **Expression seule.** Une valeur par défaut, un calcul, une condition ou un filtre est donné sans les parenthèses qui entourent toute l’expression. Un moteur qui en ajoute les fait retirer par son module, à la lecture. Le module les remet dans son script. Le reste de l’application ne les connaît pas.
- **Résultat.** La comparaison de deux bases montre ces objets. Après chaque analyse, le journal donne leur nombre et ce qui n’a pas été lu. La barre d’état compte les index et les triggers.

### Objets propres à un moteur

Ce qui n’existe pas dans les trois moteurs va dans `IDatabaseStructure.SpecificKinds`. Le module choisit ses sortes : l’application n’en connaît aucune.

- **Sorte.** `CreateSpecificKind` reçoit un nom (`Sequence`), un pluriel (`Sequences`), l’état de la lecture et les objets. Le module la déclare même sans objet, car « aucun » n’est pas « non lu ».
- **Objet.** Il a un schéma, un nom, des propriétés et parfois un texte SQL. `Table` ou `View` indique ce qui le contient. Deux objets d’une sorte ne peuvent pas avoir le même nom au même endroit.
- **Propriété.** Un nom et une valeur, écrits comme l’utilisateur les lira. `IsSql` ignore les espaces, `IsMinor` marque un détail sans effet sur les données.
- **À ne pas mettre.** Ce qui change sans modifier la structure : valeur actuelle d’une séquence, identifiant interne, date, propriétaire.
- **Lecture.** `Readings` contient aussi `SpecificObjects`. Un module qui ne lit pas encore ces objets répond `NotRead`.

Un détail propre à un moteur sur un objet commun, par exemple les colonnes incluses d’un index, va dans `SpecificProperties` de cet objet (`ISpecificDetails`) : table, colonne, clé, contrainte, index ou trigger. Les règles des propriétés sont les mêmes. Un module qui ne les lit pas répond `NotRead` pour `SpecificProperties`.

### Index, contraintes et triggers SQLite

- **Texte de la table.** Aucun `PRAGMA` ne donne les contraintes `CHECK`, les calculs des colonnes, `ON CONFLICT` ni `DEFERRABLE`. `TableText` les lit dans le texte SQL de la table, que SQLite a déjà vérifié. Les noms entre guillemets, les chaînes et les commentaires sont reconnus par `SqlWords`, avec les délimiteurs de `SqlSyntax`. Une expression entre parenthèses est copiée sans être analysée. Si un texte n’a pas la forme attendue, l’état est `Partial`.
- **Détails propres à SQLite.** `STRICT` et `WITHOUT ROWID` viennent de `pragma_table_list`, et la collation de `sqlite3_table_column_metadata`. Une table virtuelle donne son module.
- **Index.** Le texte complet est dans `Definition`. Les expressions et le filtre n’en sont pas extraits.
- **Triggers.** `TriggerHeader` lit seulement les premiers mots du texte pour trouver le moment et l’événement. Si ces mots sont inattendus, `Timing` vaut `null` et l’état est `Partial`.
- **Numérotation automatique.** Seule une colonne `AUTOINCREMENT` est signalée. Une clé `INTEGER PRIMARY KEY` simple ne l’est pas, même si SQLite lui donne aussi un numéro.
- **Noms des clés étrangères.** SQLite ne les donne pas : le module les crée, donc `IsNameGenerated` vaut vrai.

### Vues SQLite

Le module lit le nom et le texte SQL des vues dans `sqlite_schema`. SQLite évalue ensuite chaque vue pour donner ses colonnes. Il ne donne pas de type pour une expression et ne signale jamais une colonne comme obligatoire.

SQLite n’a pas de catalogue de dépendances. Le module prépare donc `SELECT * FROM` la vue, sans l’exécuter, et note chaque table que SQLite demande à lire avec `sqlite3_set_authorizer`. Les tables lues à travers d’autres vues sont comprises : `IDependencies.Tables` est complet et `IDependencies.Views` reste vide. Les tables système et les fonctions qui renvoient une table, comme `json_each`, sont ignorées.

SQLite demande la permission pour chaque colonne : le module en tire `IDependencies.UsedColumns`, toujours complet. Une table seulement comptée n’a aucune colonne utilisée.

Si SQLite ne peut pas préparer une vue, par exemple parce qu’une table, une colonne ou une fonction n’existe pas, le module la conserve sans colonnes. Il met la raison dans `IView.DependenciesError` et écrit un avertissement dans le journal.

Un module qui ne connaît pas les tables d’une vue laisse `IView.Dependencies` à `null` et donne la raison dans `DependenciesError`. Sans raison, l’application en met une par défaut.

SQLite n’a pas de catalogue des tables utilisées par une vue. `IView.Dependencies` vaut donc `null`, ce qui veut dire « inconnu » et non « aucune table ».

SQLite n’a pas de procédures stockées : la liste reste vide.

## Module SQL Server

Le module `SqlServer` suit la même organisation que `SQLite`. Il utilise le pilote officiel `Microsoft.Data.SqlClient` et fonctionne avec SQL Server et Azure SQL.

| Classe de `SqlServer` | Rôle |
|---|---|
| `ConnectionSettings` | Paramètres de la connexion. |
| `ConnectionStringFactory` | Contrôle les paramètres et crée la chaîne de connexion. |
| `ServerConnection` | Ouvre la connexion, explique les échecs et liste les bases du serveur. |
| `StructureReader` | Lit la structure dans le catalogue de la base. |
| `EntraSignIn` | Indique à Windows la fenêtre au-dessus de laquelle afficher la connexion interactive. |
| `SqlSyntax` | Décrit les mots et les délimiteurs du dialecte, et vérifie un script. |
| `SqlExecution`, `ValueReader` | Exécutent une requête et convertissent ses valeurs en textes. |
| `Migrations` | Écrit le script de migration. |

### Authentifications

| Choix | Champs demandés |
|---|---|
| Windows | Aucun |
| SQL Server login | Nom et mot de passe |
| Microsoft Entra - interactive sign-in | Nom, facultatif |
| Microsoft Entra - current Windows account | Nom, facultatif |
| Microsoft Entra - service principal | Identifiant et secret du client |
| Microsoft Entra - managed identity, workload identity, default | Identifiant du client, facultatif |

Deux modes du pilote sont absents. `ActiveDirectoryPassword` est obsolète et incompatible avec l’authentification à plusieurs facteurs. `ActiveDirectoryDeviceCodeFlow` sert aux appareils sans navigateur ; la connexion interactive le remplace.

### Options de connexion

- **Serveur.** Le texte est transmis tel quel : `serveur`, `serveur\instance`, `serveur,port`, `tcp:`, `np:`, adresse IPv6, `(localdb)\nom` ou adresse Azure.
- **Chiffrement.** Il est obligatoire par défaut et le certificat du serveur est vérifié. L’option **Trust the server certificate** supprime cette vérification, sauf avec le chiffrement `Strict`.
- **Propriétés supplémentaires.** Elles acceptent les autres propriétés de la chaîne de connexion. Une propriété qui possède son propre champ est refusée, notamment le mot de passe.
- **`MultiSubnetFailover`.** Le pilote l’active de lui-même lorsqu’il est utile. Les propriétés supplémentaires permettent de le changer.
- **Connexion interactive.** Elle dispose d’au moins 180 secondes, car ce délai comprend la saisie de l’utilisateur.

### Structure lue

Le module lit seulement les vues du catalogue, avec une requête par type d’objet. Il ne lit aucune ligne des tables. Les tables système et celles des outils de SQL Server sont exclues. Les tables d’historique sont conservées.

| Objet | Contenu lu |
|---|---|
| Vue | Colonnes, texte SQL, tables, vues et fonctions utilisées directement |
| Procédure stockée | Paramètres dans l’ordre, texte SQL, tables, vues, procédures et fonctions utilisées directement |
| Fonction | Texte SQL, tables, vues et fonctions utilisées directement |

- **Sens des paramètres.** SQL Server ne distingue pas un paramètre de sortie d’un paramètre d’entrée et de sortie. Tout paramètre `OUTPUT` est donc enregistré comme `InputOutput`.
- **Texte SQL illisible.** Il est chiffré, ou le compte n’a pas la permission `VIEW DEFINITION`. L’objet est conservé sans texte, et un seul avertissement donne le nombre d’objets concernés.
- **Tables utilisées par une vue, une procédure ou une fonction.** Elles viennent de `sys.sql_expression_dependencies`. Un synonyme est remplacé par son objet s’il est dans la même base. Un objet disparu ou d’une autre base ou écrit en .NET est ignoré, avec un seul avertissement pour tous.
- **Tables d’une procédure.** Les tables lues et modifiées sont comprises. SQL Server ne signale pas les tables temporaires, les variables de type table ni les objets système. Une table créée après la procédure est bien trouvée.
- **Colonnes utilisées.** Elles viennent de [`sys.dm_sql_referenced_entities`](https://learn.microsoft.com/sql/relational-databases/system-dynamic-management-views/sys-dm-sql-referenced-entities-transact-sql), lus et modifiés, avec le détail de `SELECT *`. Les objets sont lus par groupes de 100. Un objet qui ne compile plus arrête toute la requête : son groupe est alors relu objet par objet.
- **Colonnes utilisées incomplètes.** La liste d’une table vaut `null` si SQL Server la signale incomplète (table temporaire dans la même instruction), pour un `INSERT` sans liste de colonnes, un `TRUNCATE`, un synonyme ou un objet qui ne compile plus.
- **Procédure appelée sans son schéma.** SQL Server cherche dans le schéma par défaut de l’utilisateur, puis dans `dbo`. Le module prend celle de `dbo`, la seule qui ne dépend pas de l’utilisateur.
- **SQL dynamique.** SQL Server ne connaît pas les tables ni les colonnes d’un texte SQL construit pendant l’exécution, et ne signale pas qu’il y en a un. Une procédure peut donc utiliser plus de tables que celles affichées.
- **Droits nécessaires pour ces tables.** `VIEW DEFINITION` sur la base et `SELECT` sur `sys.sql_expression_dependencies`. Sans eux, l’analyse continue, `Dependencies` vaut `null` et un avertissement l’explique.
- **Fonctions.** Celles qui renvoient une valeur et celles qui renvoient une table sont lues. Leurs paramètres ne sont pas conservés. Les fonctions appelées par une contrainte, une colonne calculée ou un trigger sont dans la liste, mais ce lien n’est pas suivi.
- **Procédures et fonctions .NET (CLR).** Elles sont conservées, avec leurs paramètres pour les procédures. Elles n’ont pas de texte SQL, donc leurs tables sont inconnues et `DependenciesError` le dit.
- **Procédures numérotées.** Seule la première est lue, avec ses tables. Cette fonction de SQL Server est dépréciée.

Pour les index, les contraintes et les triggers :

- **Index.** Ceux des tables et des vues sont lus. Les colonnes incluses sont une propriété, dans l’ordre alphabétique, car leur ordre n’a pas d’effet. Un index columnstore n’a pas de colonne de clé : ses colonnes sont toutes incluses. S’il est clustered, il contient toute la table et elles ne sont pas répétées.
- **Parenthèses.** SQL Server garde `((0))` pour `0`. `ExpressionText` retire ce qui entoure toute l’expression, avec l’analyseur de SQL Server (ScriptDom) : `(1)+(2)` ne change pas.
- **Valeur par défaut.** Elle vient de sa contrainte. Un ancien objet lié avec `sp_bindefault` donne son texte `CREATE DEFAULT`.
- **Triggers.** Ceux des tables et des vues sont lus. Ceux de la base elle-même sont avec les objets propres à SQL Server. Ceux du serveur ne sont pas lus. Un trigger chiffré ou .NET est conservé sans texte, et l’état est `Partial`.
- **Droits.** Sans `VIEW DEFINITION` sur la base, toutes les lectures sont `Partial`.

`StructureReader` lit aussi des propriétés propres à SQL Server :

- **Numérotation (`IDENTITY`).** Le départ et le pas sont lus, jamais le dernier numéro donné.
- **Collation.** Elle est donnée seulement si elle diffère de celle de la base.
- **Contrainte.** `is_disabled` et `is_not_trusted`, pour une clé étrangère ou une contrainte `CHECK`.
- **Table temporelle.** Sa période et sa table d’historique. Le nom `MSSQL_TemporalHistoryFor_…` contient un identifiant interne : il est remplacé par « Chosen by the database », et la table d’historique reçoit `CreatedFor`. Avant SQL Server 2016, cette lecture est ignorée.

`SpecificObjectReader` lit les objets propres à SQL Server :

- **Séquences.** La valeur actuelle n’est pas lue. Le départ est une différence mineure, car SQL Server le remplace quand la séquence est redémarrée.
- **Synonymes.** Le nom de la base elle-même est retiré de la cible. Celui d’une autre base reste.
- **Types.** Les types alias et les types table sont dans une seule sorte, **Types**. Les noms des contraintes d’un type table sont choisis par SQL Server : ils ne sont pas lus. Les types .NET sont ignorés.
- **Triggers de la base.** Un groupe d’événements est donné avec son nom.
- **Partitions.** Les fonctions et les schémas de partition sont deux sortes.

SQL Server cache sans erreur les objets que le compte n’a pas le droit de voir. Sans la permission `VIEW DEFINITION`, le module écrit donc un avertissement dans le journal : des objets peuvent manquer.

## Module PostgreSQL

Le module `PostgreSQL` suit la même organisation que `SqlServer`. Il utilise le pilote [Npgsql](https://www.npgsql.org/doc/). Il fonctionne avec PostgreSQL 14 ou une version plus récente, et refuse une version plus ancienne avec un message. PostgreSQL 14 est la première version qui enregistre ce qu’utilise le corps d’une fonction (`pg_proc.prosqlbody`). Les tests ont été exécutés avec les versions 14 et 19.

| Classe de `PostgreSQL` | Rôle |
|---|---|
| `ConnectionSettings` | Paramètres de la connexion. |
| `ConnectionStringFactory` | Contrôle les paramètres et crée la chaîne de connexion. |
| `ServerConnection` | Ouvre la connexion, explique les échecs et liste les bases du serveur. |
| `StructureReader` | Lit la structure dans le catalogue de la base. |
| `SqlSyntax`, `SqlSpan` | Décrivent les mots et les délimiteurs du dialecte. |
| `SqlExecution` | Exécute une requête. Le serveur écrit lui-même les valeurs en texte. |
| `Migrations` | Écrit le script de migration. |

### Connexion à PostgreSQL

| Authentification | Champs demandés |
|---|---|
| User name and password | Nom et mot de passe |
| Password file (.pgpass) | Nom, et fichier facultatif. Sans fichier, Npgsql lit `%APPDATA%\postgresql\pgpass.conf` |
| Windows (SSPI or Kerberos) | Nom, facultatif |
| No password (client certificate or trust) | Nom |

- **Chiffrement.** Par défaut, le certificat et le nom du serveur sont vérifiés, comme pour SQL Server. Un PostgreSQL installé sans certificat refuse ce mode : il faut choisir **Only if the server supports it** ou **Disabled**. Le mode `Allow` de Npgsql est absent, car il commence sans chiffrement.
- **Certificats.** Le certificat racine remplace ceux de Windows. Le certificat du client, sa clé et son mot de passe servent si le serveur les demande.
- **Chiffrement GSS.** Il est désactivé, car Npgsql le préférerait au mode choisi. `GSS Encryption Mode` dans les propriétés supplémentaires le rétablit.
- **Liste des bases.** PostgreSQL se connecte toujours à une base. Le module ouvre `postgres`, ou la base saisie si `postgres` est absente ou refusée.
- **Variables d’environnement.** Npgsql lit `PGPASSWORD`, `PGSSLROOTCERT` et les autres variables de PostgreSQL pour les valeurs que la page n’envoie pas.
- **Secrets.** Le mot de passe et celui de la clé sont protégés avec toute la connexion, comme pour SQL Server.

### Structure lue dans PostgreSQL

Le module lit seulement les catalogues, dans une transaction en lecture seule qui voit la base à un seul moment. PostgreSQL écrit toutefois les textes SQL avec l’état le plus récent. Aucune ligne des tables n’est lue. Les schémas système, les objets temporaires et les objets des extensions sont exclus. Aucun droit particulier n’est nécessaire : PostgreSQL montre ses catalogues à tous les utilisateurs.

- **Tables.** Les tables, les tables partitionnées, leurs partitions et les tables distantes sont lues. PostgreSQL copie les clés étrangères sur chaque partition ; seul le lien créé sur la table partitionnée est gardé. Une partition n’a donc pas de lien.
- **Vues.** Les vues matérialisées sont dans la même liste, et leur texte commence par `CREATE MATERIALIZED VIEW`. PostgreSQL ne garde pas le texte d’origine d’une vue : il le réécrit, sans ses commentaires.
- **Noms.** Plusieurs fonctions peuvent porter le même nom. Les types de leurs paramètres sont alors ajoutés : `twice(integer)`, `twice(numeric)`. Une fonction seule garde son nom simple.
- **Schémas.** Chaque nom est écrit avec son schéma dans les textes SQL et les types, quels que soient les réglages de l’utilisateur.
- **Paramètres sans nom.** Ils prennent leur position, `$1` ou `$2`, comme dans PostgreSQL.
- **Index.** Ceux des tables et des vues matérialisées sont lus, avec leurs expressions et leur filtre. Le texte complet, avec la méthode et les colonnes incluses, est dans `Definition`.
- **Parenthèses.** PostgreSQL donne `(price * 2)` pour `price * 2`. `ExpressionText` les retire. Il ne touche pas aux propriétés propres à PostgreSQL, par exemple la condition d’une politique d’accès.
- **Partitions.** PostgreSQL y copie les index, les contraintes et les triggers de la table. Seuls les originaux sont gardés, avec ceux créés sur la partition elle-même.
- **Triggers.** Le texte est celui du trigger. Son code est dans la fonction qu’il appelle, lue avec les autres fonctions. L’événement `TRUNCATE` n’existe que dans PostgreSQL : le module le donne dans `SpecificProperties`, sous le nom **Other event**. Les triggers internes des clés étrangères sont ignorés.
- **Numérotation automatique.** Elle comprend `GENERATED AS IDENTITY` et `serial`. Une séquence partagée entre plusieurs colonnes est seulement une valeur par défaut.
- **Fonctions d’un type.** PostgreSQL crée des fonctions avec chaque type `RANGE`. Elles appartiennent au type et ne sont pas dans la liste.
- **Versions.** Une colonne du catalogue ajoutée par PostgreSQL 15 ou 18 est lue avec `to_jsonb` : elle est vide dans une version plus ancienne, sans erreur.

`SpecificObjectReader` lit les objets propres à PostgreSQL : séquences, types, contraintes `EXCLUDE`, règles, politiques d’accès aux lignes, extensions et triggers d’événement. La valeur actuelle d’une séquence n’est jamais lue. Les options d’une table distante ne le sont pas non plus, car elles peuvent contenir un secret.

`KindNames` et `PropertyNames` contiennent les noms des sortes d’objets et des détails. Les lecteurs et le script de migration utilisent les mêmes. Pour une clé, l’analyse lit aussi `WITHOUT OVERLAPS` ou `PERIOD`, et les colonnes de `ON DELETE SET NULL (…)`.

### Objets utilisés dans PostgreSQL

Les liens viennent de [`pg_depend`](https://www.postgresql.org/docs/19/catalog-pg-depend.html), jamais d’une lecture du texte SQL :

| Objet | Liens connus |
|---|---|
| Vue, vue matérialisée | Tables, vues et fonctions utilisées directement |
| Fonction ou procédure SQL écrite avec `BEGIN ATOMIC` ou `RETURN` | Tables, vues et fonctions utilisées directement |
| Agrégat | Fonctions qui le calculent. Il n’a pas de texte SQL |
| Fonction ou procédure dont le corps est un texte : PL/pgSQL, SQL entre `$$`, autres langages | Aucun |

La dernière ligne concerne la plupart des fonctions. La [documentation](https://www.postgresql.org/docs/19/ddl-depend.html) l’explique : PostgreSQL lit ce corps seulement à l’exécution. `DependenciesError` donne cette raison et le texte SQL reste lisible. L’extension `plpgsql_check` sait analyser ce code, mais elle doit être installée sur le serveur. Le module ne l’utilise pas.

Les colonnes utilisées viennent du numéro de colonne dans `pg_depend`. Une ligne utilisée en entier, comme `to_jsonb(p)`, n’y est pas visible : le module la trouve dans le texte analysé par PostgreSQL, et la liste des colonnes vaut alors `null` pour les tables de cet objet.
