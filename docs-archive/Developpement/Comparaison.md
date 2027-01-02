# Comparaison de deux bases

## Découpage

| Élément | Rôle |
|---|---|
| `IDatabaseComparisonService` | Lit les deux structures enregistrées et donne leurs différences. Aligne les lignes de deux textes |
| `StructureConverter` | Convertit les objets typés en une forme commune, `ComparableElement` |
| `StructureComparer` | Compare deux listes d’éléments communs. Ne connaît aucun type d’objet |
| `SqlTextNormalizer` | Ignore les espaces d’un texte SQL, avec la syntaxe donnée par le module |
| `LineComparer` | Aligne deux textes ligne par ligne |
| `ComparisonViewModel`, `ComparisonPage` | Choix des bases et lancement de la comparaison. Ce view model coordonne les trois suivants, qui ne l’appellent jamais |
| `DifferenceListViewModel` | Liste des différences, recherche, filtres et ligne sélectionnée |
| `DifferenceDetailsViewModel` | Détail de la ligne sélectionnée |
| `ScriptChoicesViewModel` | Différences choisies pour le script |
| `DifferenceAdapter`, `PropertyDifferenceAdapter`, `ObjectTypeAdapter`, `UnreadPartAdapter` | Dans l’interface. Convertissent les faits en lignes et en `ComparisonPropertyDto`, avec leurs textes |
| `DifferenceText` | Dans chaque module. Écrit les mêmes faits dans les commentaires du script |

Le calcul est dans le domaine. Il ne contient ni SQL ni nom de moteur. Un nouveau type d’objet demande seulement une conversion.

Les objets propres à un moteur n’en demandent même pas. Le module donne leur sorte (`ISpecificKind`), avec un nom au singulier et un nom au pluriel pour le titre de la section, puis leurs propriétés. `IDifference.SpecificKind` transmet cette sorte : l’écran affiche ses noms sans la connaître.

Les détails propres à un moteur sur un objet commun (`ISpecificDetails.SpecificProperties`) s’ajoutent à ses propriétés. Une propriété absente d’un seul côté est une différence, sauf si l’analyse de ce côté n’a pas lu `SpecificProperties` : sa valeur est alors inconnue.

## Des faits, pas des textes

Le résultat ne contient aucun texte d’écran.

- `IDifference.ObjectType` et `OwnerType` sont des valeurs de `ObjectTypeEnum`. Le titre d’une section est écrit par `ObjectTypeAdapter`.
- `IPropertyDifference.Property` est une valeur de `ComparedPropertyEnum`. Elle dit ce qui diffère, par exemple `IsNullable` ou `ColumnOrder`. La valeur reste dans l’objet : `IColumn.IsNullable` est un booléen, et l’ordre des colonnes est celui de `ITable.Columns`.
- `ReferenceItem` et `ComparedItem` donnent la colonne d’une vue, le paramètre ou le détail propre à un moteur dont parle la propriété.
- `IDifference.Obstacle` dit pourquoi un objet ne peut pas être comparé. `ReadingReason` contient seulement la raison donnée par l’analyse.
- `IUnreadPart` décrit une partie que les analyses n’ont pas entièrement lue.
- Un détail propre à un moteur garde le nom et la valeur donnés par son module. Le reste de l’application les affiche sans les lire.

Un module cherche ses propres détails par leur nom, avec son `PropertyNames`. Quand un de ces noms change, `PropertyNames.OldNames` garde l’ancien : une analyse déjà enregistrée le contient encore, et le script oublierait sinon ce détail. Comparée à une nouvelle analyse, l’ancienne montre pourtant ce détail comme différent, jusqu’à la prochaine analyse. C’est aussi le cas des expressions de SQL Server et de PostgreSQL : une ancienne analyse a encore les parenthèses ajoutées par le moteur. Son script reste valide.

## Reconnaître un objet

1. Par son type, son schéma et son nom exact, dans la même table ou la même vue.
2. Sinon, par son contenu, si son nom a été choisi par la base dans au moins un des deux cas. SQL Server donne par exemple un nom différent dans chaque base.

Une table n’a qu’une clé primaire : son nom ne sert jamais à la reconnaître.

Une table créée par la base pour en compléter une autre, avec un nom choisi par la base (`ITable.CreatedFor`), est reconnue par la table qu’elle complète. Un index qui contient ce nom est reconnu par ses colonnes.

## Ne jamais conclure sans savoir

Chaque analyse enregistre ce qu’elle a pu lire (`IDatabaseStructure.Readings`).

- Partie non lue d’un côté : ses objets ne sont pas annoncés comme absents. Une seule ligne signale la partie.
- Partie lue partiellement : un objet absent est **Cannot be compared**.
- Sorte propre à un moteur : elle a sa propre lecture. Si une analyse ne connaît pas la sorte, elle est non lue, jamais absente.
- Valeur non lue : elle est affichée **Not read**.
- Analyse antérieure à cet enregistrement : les tables, les vues, les procédures et les fonctions sont considérées comme lues partiellement, le reste comme non lu.
- « No difference » n’est affiché que si tout a été lu des deux côtés.

## Comparer les textes

Le domaine n’accepte aucun package. `LineComparer` cherche donc lui-même la plus longue suite de lignes communes, une méthode classique. Les lignes identiques du début et de la fin sont retirées avant le calcul. Au-delà de 25 millions de cases, soit deux blocs de 5 000 lignes, la partie qui change est marquée d’un seul bloc.

## Script de migration

| Élément | Rôle |
|---|---|
| `IMigrationService` | Transmet au module les différences choisies, les deux structures et les dates d’analyse. Ne connaît aucun moteur |
| `ISqlSyntax.WriteMigration` | Écrit le script, ou renvoie `null` si le module ne sait pas le faire |
| `ISqlSyntax.Check` | Donne les erreurs de syntaxe, ou `null` si le module ne sait pas les chercher. Une liste vide ne veut donc jamais dire « non vérifié » |
| `MigrationScriptViewModel` | Texte du panneau, modifications, contrôle de la syntaxe et enregistrement |
| `ScriptEditor`, `ErrorMarker` | Édition avec AvalonEdit et soulignement des erreurs |
| `ISqlSyntax.ScriptEncoding` | Encodage du fichier, choisi par le module. SQL Server demande de l’UTF-8 avec BOM, car sans lui ses outils lisent mal les accents. PostgreSQL et SQLite demandent de l’UTF-8 sans BOM |
| `ITextFileStorage` | Écrit le fichier avec cet encodage |

Chaque différence garde les objets dont elle vient (`IDifference.ReferenceObject`, `ComparedObject` et leurs propriétaires). Le module travaille avec ces objets, jamais avec les textes affichés.

L’application n’exécute jamais le script. Aucun contrat ne le permet.

Si les textes SQL enregistrés d’une des deux bases ne peuvent pas être lus (`IDatabaseStructure.TextsError`), `MigrationService` n’appelle pas le module. Il renvoie seulement un commentaire avec la raison, car le script perdrait ces textes.

### Écriture pour SQL Server

Les classes sont dans `SqlServer/Migrations`. `MigrationPlan` décide, les classes `…Writer` écrivent, et `MigrationScript` range les blocs et les avertissements.

- **Ordre.** Ce qui bloque est retiré d’abord (clés étrangères, contraintes, index, triggers, modules liés par `SCHEMABINDING`), puis viennent les types, les tables, les colonnes, les clés et les contraintes, les modules dans l’ordre de leurs dépendances, et enfin les clés étrangères.
- **Transaction.** `SET XACT_ABORT ON`, une seule transaction, et un lot par commande. Après chaque lot, `IF @@ERROR <> 0 OR @@TRANCOUNT = 0 SET NOEXEC ON;` arrête la suite. Une simple transaction ne suffirait pas : après une annulation, les lots suivants s’exécuteraient hors d’elle.
- **Suppressions.** Elles sont toujours en commentaire, dans leur propre partie.
- **Texte d’un module.** SQL Server garde les commentaires placés dans le même lot. La description est donc dans un lot séparé. `CREATE` devient `ALTER` grâce à l’analyseur officiel, jamais par remplacement de texte.
- **Choix partiel.** `MigrationPlan` retire ce qui ne peut pas marcher sans une autre différence, et le script en donne la raison.
- **Package.** `Microsoft.SqlServer.TransactSql.ScriptDom` (licence MIT) est l’analyseur de Microsoft. Seul le module SQL Server le connaît.

`MigrationTests` exécute les scripts sur deux bases LocalDB temporaires : le script entier dans les deux sens, une erreur au milieu, puis chaque différence choisie seule.

### Écriture pour SQLite

Les classes sont dans `SQLite/Migrations`, avec les mêmes rôles : `MigrationPlan` décide, les classes `…Writer` écrivent, et `MigrationScript` range les blocs. `TableDesign` décrit une table à un moment de la migration et écrit son SQL.

- **ALTER ou nouvelle table.** `ALTER TABLE ADD COLUMN` sert pour une nouvelle colonne facultative ou avec une valeur par défaut constante, avec sa clé étrangère s’il en a une. Tout autre changement recrée la table une seule fois : nouvelle table, copie des lignes, suppression de l’ancienne, puis changement de nom. C’est la méthode que SQLite recommande.
- **Ce qui est gardé.** La nouvelle table garde ce qui n’a pas été choisi et ce que la référence n’a pas. Les numéros internes des lignes et le prochain numéro `AUTOINCREMENT` sont gardés aussi.
- **Vues et triggers.** `PRAGMA legacy_alter_table = ON` empêche SQLite de modifier ou de refuser les textes qui citent la table. Seuls les triggers de la table sont recréés, à partir de leur texte.
- **Tout ou rien.** SQLite ne sait pas arrêter un script, et certains outils continuent après une erreur. Chaque étape écrit donc une preuve dans une table temporaire. À la fin, `INSERT OR ROLLBACK` annule tout s’il manque une preuve, si les clés étrangères sont restées actives ou s’il y a de nouvelles lignes orphelines.
- **Points de reprise.** Un disque plein, par exemple, peut annuler la transaction elle-même. Un `SAVEPOINT` avant chaque commande empêche alors la suivante d’être enregistrée seule. `RELEASE migration` enregistre seulement si le premier point de reprise existe encore.
- **Base changée depuis l’analyse.** Une table recréée doit encore ressembler à son analyse. Sinon, une colonne ou un index récent serait perdu, et le script annule tout.
- **Base modifiée après son analyse.** Avant de recréer une table ou une vue, le script compare avec l’analyse les colonnes et les clés de la table, et le texte complet des index et des triggers. Une différence annule tout et demande une nouvelle analyse. Une contrainte `CHECK`, le détail d’une clé étrangère ou le texte d’une vue n’est pas contrôlé.
- **Suppressions.** SQLite ne sait presque rien supprimer seul dans une table. Un seul bloc en commentaire recrée donc la table sans ses colonnes, clés et contraintes en trop.

L’analyse ne lit pas les commentaires du texte d’une table ni les noms de ses clés. Une table recréée les perd, et le début du script le dit.

Les `MigrationTests` de `Modules.SQLite` exécutent les scripts sur des fichiers temporaires, avec un outil qui s’arrête à la première erreur et un autre qui continue. Ils mettent une erreur à la place de chaque commande, annulent la transaction après chacune et limitent la taille du fichier.

### Écriture pour PostgreSQL

Les classes sont dans `PostgreSQL/Migrations`, avec les mêmes rôles. `RebuiltObjects` trouve ce qui doit être retiré un moment, `TablePartFactory` écrit les clés, contraintes, index, triggers, règles et politiques, et `RoutineText` lit l’en-tête d’une fonction.

- **ALTER.** PostgreSQL change une table sans la recréer. Un changement de type demande `USING` seulement si la conversion n’est pas automatique, avec un avertissement.
- **Ordre.** L’analyse écrit chaque nom avec son schéma. Le module cherche donc ces noms dans les textes pour savoir qui utilise quoi. `MigrationStep.Order` range les étapes : chaque objet vient après ceux qu’il utilise. Les retraits et les suppressions suivent l’ordre inverse. Les clés étrangères, les triggers, les règles et les politiques viennent à la fin.
- **Objets retirés un moment.** PostgreSQL refuse de changer une colonne qu’une vue utilise, et `CREATE OR REPLACE` n’accepte que peu de changements. Le module retire exactement les objets concernés, y compris ceux qui en dépendent à leur tour, puis les recrée. Il n’écrit jamais `CASCADE`.
- **Numéros.** Une colonne auto-incrémentée garde son prochain numéro. Quand le mode change, un bloc `DO` lit le dernier numéro et le donne à la nouvelle séquence.
- **Tout ou rien.** Après une erreur, PostgreSQL refuse chaque commande jusqu’à la fin de la transaction, et `COMMIT` devient une annulation. Le paramètre `migration.result` est donné dans la transaction : il disparaît avec elle, donc le dernier résultat est toujours juste.
- **Nouvelle valeur d’un type.** PostgreSQL l’ajoute, mais refuse de l’utiliser avant la fin de la transaction. Ce qui l’utilise attend donc un deuxième script, et la raison est écrite.
- **Fonctions.** `check_function_bodies = off` permet de créer deux fonctions qui s’appellent l’une l’autre. PostgreSQL ne contrôle donc pas leur contenu, et le début du script le dit.
- **Nom d’une fonction.** L’analyse ajoute les types au nom quand plusieurs fonctions ont le même. `MigrationPlan` reconnaît une même fonction sous ces deux noms.

Les `MigrationTests` de `Modules.PostgreSQL` exécutent les scripts avec `psql` sur le serveur temporaire : script entier et suppressions dans les deux sens, chaque différence seule, et une erreur avant chaque commande.

## Navigation

La fenêtre a deux emplacements superposés : `PageHost` pour la page et `ToolHost` pour un outil. La page reste vivante derrière l’outil. Le diagramme et une perspective en cours de modification sont donc conservés, sans question. Ouvrir une autre base ferme l’outil, avec la question habituelle si une perspective est en cours. Fermer l’outil ou l’application demande aussi confirmation si le script contient des modifications non enregistrées.
