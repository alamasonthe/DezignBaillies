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
| `DifferenceAdapter`, `PropertyDifferenceAdapter` | Convertissent les différences et leurs propriétés en lignes, avec leurs textes |

Le calcul est dans le domaine. Il ne contient ni SQL ni nom de moteur. Un nouveau type d’objet demande seulement une conversion.

Les objets propres à un moteur n’en demandent même pas. Le module donne leur sorte (`ISpecificKind`), avec un nom au singulier et un nom au pluriel pour le titre de la section, puis leurs propriétés. `IDifference.GroupName` contient ce titre : l’écran ne connaît donc aucune sorte.

Les détails propres à un moteur sur un objet commun (`ISpecificDetails.SpecificProperties`) s’ajoutent à ses propriétés. Une propriété absente d’un seul côté est une différence, sauf si l’analyse de ce côté n’a pas lu `SpecificProperties` : sa valeur est alors inconnue.

## Reconnaître un objet

1. Par son type, son schéma et son nom exact, dans la même table ou la même vue.
2. Sinon, par son contenu, si son nom a été choisi par la base dans au moins un des deux cas. SQL Server donne par exemple un nom différent dans chaque base.

Une table n’a qu’une clé primaire : son nom ne sert jamais à la reconnaître.

Une table créée par la base pour en compléter une autre, avec un nom choisi par la base (`ITable.CreatedFor`), est reconnue par la table qu’elle complète. Un index qui contient ce nom est reconnu par ses champs.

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

### Écriture pour SQL Server

Les classes sont dans `SqlServer/Migrations`. `MigrationPlan` décide, les classes `…Writer` écrivent, et `MigrationScript` range les blocs et les avertissements.

- **Ordre.** Ce qui bloque est retiré d’abord (clés étrangères, contraintes, index, triggers, modules liés par `SCHEMABINDING`), puis viennent les types, les tables, les champs, les clés et les contraintes, les modules dans l’ordre de leurs dépendances, et enfin les clés étrangères.
- **Transaction.** `SET XACT_ABORT ON`, une seule transaction, et un lot par commande. Après chaque lot, `IF @@ERROR <> 0 OR @@TRANCOUNT = 0 SET NOEXEC ON;` arrête la suite. Une simple transaction ne suffirait pas : après une annulation, les lots suivants s’exécuteraient hors d’elle.
- **Suppressions.** Elles sont toujours en commentaire, dans leur propre partie.
- **Texte d’un module.** SQL Server garde les commentaires placés dans le même lot. La description est donc dans un lot séparé. `CREATE` devient `ALTER` grâce à l’analyseur officiel, jamais par remplacement de texte.
- **Choix partiel.** `MigrationPlan` retire ce qui ne peut pas marcher sans une autre différence, et le script en donne la raison.
- **Package.** `Microsoft.SqlServer.TransactSql.ScriptDom` (licence MIT) est l’analyseur de Microsoft. Seul le module SQL Server le connaît.

`MigrationTests` exécute les scripts sur deux bases LocalDB temporaires : le script entier dans les deux sens, une erreur au milieu, puis chaque différence choisie seule.

### Écriture pour SQLite

Les classes sont dans `SQLite/Migrations`, avec les mêmes rôles : `MigrationPlan` décide, les classes `…Writer` écrivent, et `MigrationScript` range les blocs. `TableDesign` décrit une table à un moment de la migration et écrit son SQL.

- **ALTER ou nouvelle table.** `ALTER TABLE ADD COLUMN` sert pour un nouveau champ facultatif ou avec une valeur par défaut constante, avec sa clé étrangère s’il en a une. Tout autre changement recrée la table une seule fois : nouvelle table, copie des lignes, suppression de l’ancienne, puis changement de nom. C’est la méthode que SQLite recommande.
- **Ce qui est gardé.** La nouvelle table garde ce qui n’a pas été choisi et ce que la référence n’a pas. Les numéros internes des lignes et le prochain numéro `AUTOINCREMENT` sont gardés aussi.
- **Vues et triggers.** `PRAGMA legacy_alter_table = ON` empêche SQLite de modifier ou de refuser les textes qui citent la table. Seuls les triggers de la table sont recréés, à partir de leur texte.
- **Tout ou rien.** SQLite ne sait pas arrêter un script, et certains outils continuent après une erreur. Chaque étape écrit donc une preuve dans une table temporaire. À la fin, `INSERT OR ROLLBACK` annule tout s’il manque une preuve, si les clés étrangères sont restées actives ou s’il y a de nouvelles lignes orphelines.
- **Points de reprise.** Un disque plein, par exemple, peut annuler la transaction elle-même. Un `SAVEPOINT` avant chaque commande empêche alors la suivante d’être enregistrée seule. `RELEASE migration` enregistre seulement si le premier point de reprise existe encore.
- **Base changée depuis l’analyse.** Une table recréée doit encore ressembler à son analyse. Sinon, un champ ou un index récent serait perdu, et le script annule tout.
- **Suppressions.** SQLite ne sait presque rien supprimer seul dans une table. Un seul bloc en commentaire recrée donc la table sans ses champs, clés et contraintes en trop.

L’analyse ne lit pas les commentaires du texte d’une table ni les noms de ses clés. Une table recréée les perd, et le début du script le dit.

Les `MigrationTests` de `Modules.SQLite` exécutent les scripts sur des fichiers temporaires, avec un outil qui s’arrête à la première erreur et un autre qui continue. Ils mettent une erreur à la place de chaque commande, annulent la transaction après chacune et limitent la taille du fichier.

## Navigation

La fenêtre a deux emplacements superposés : `PageHost` pour la page et `ToolHost` pour un outil. La page reste vivante derrière l’outil. Le diagramme et une perspective en cours de modification sont donc conservés, sans question. Ouvrir une autre base ferme l’outil, avec la question habituelle si une perspective est en cours. Fermer l’outil ou l’application demande aussi confirmation si le script contient des modifications non enregistrées.
