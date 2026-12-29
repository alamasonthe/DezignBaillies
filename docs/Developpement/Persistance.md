# Base de données de l’application

L’application enregistre ses données dans un fichier SQLite, avec Entity Framework Core. Tout le code se trouve dans le projet `Infrastructure/PersistenceSqlite`, dont le nom indique la technologie. Seul Bootstrap référence ce projet. Les autres ne connaissent que ses contrats, dans `DezignBaillies.Contracts/Persistence` :

- `IApplicationStorage` prépare la base.
- `IDatabaseRepository` lit et enregistre les bases analysées, leur connexion et leur structure.
- `IPerspectiveRepository` lit et enregistre les perspectives d’une base.
- `IFavoriteRepository` lit et enregistre les champs favoris d’une base.

Le chemin du fichier est le paramètre `DatabasePath`.

## Organisation du projet

| Emplacement | Contenu |
|---|---|
| Racine | Les classes qui implémentent les contrats : `ApplicationStorage`, `DatabaseRepository`, `PerspectiveRepository` et `FavoriteRepository`. |
| `Dtos` | Les classes enregistrées, une par table. Leur nom se termine par `Dto`. |
| `Adapters` | La conversion entre les DTO et le domaine. |
| `EF` | La création et la mise à jour de la base : `ApplicationDbContext`, `DatabaseUpdater` et `DesignTimeDbContextFactory`. |
| `EF/Migrations` | L’historique du modèle, une migration par changement. |

## Changer de technologie

1. Créer un projet à côté de `PersistenceSqlite`, nommé selon sa technologie, par exemple `PersistencePostgreSql`.
2. Y implémenter `IApplicationStorage`, `IDatabaseRepository`, `IPerspectiveRepository` et `IFavoriteRepository`.
3. Dans Bootstrap, remplacer la référence du projet et les enregistrements de `InfrastructureBootstrap`.

Le domaine, l’interface et les modules ne changent pas. Les données existantes ne sont pas reprises automatiquement. Le paramètre `DatabasePath` désigne un fichier : une technologie sans fichier demande aussi d’adapter **Settings**.

## Préparation au démarrage

`ApplicationStorage.PrepareAsync` est appelé au démarrage, puis à chaque fermeture de **Settings**, car l’emplacement peut avoir changé. Au démarrage, il s’exécute en arrière-plan pendant le chargement des modules et de la fenêtre, car la première utilisation d’Entity Framework est lente. La page d’accueil affiche « Loading databases... » en attendant.

| État du fichier | Résultat |
|---|---|
| Absent | Le dossier et la base sont créés. |
| À jour | Rien n’est modifié. |
| Plus ancien | La base est copiée à côté du fichier, puis les migrations manquantes sont appliquées. |
| Créé par une version plus récente | Refusé, sans modification. |
| Base d’une autre application | Refusé, sans modification. |
| Verrouillé par une autre mise à jour | Refusé après 15 secondes. Le verrou n’est jamais supprimé automatiquement. |

Si la base ne peut pas être utilisée, la page d’accueil affiche la raison et ne propose plus **New connection**. L’application reste ouverte pour que l’emplacement puisse être changé dans **Settings**.

Changer d’emplacement ouvre ou crée la base au nouvel endroit. L’ancien fichier n’est ni déplacé ni supprimé.

## Table `Databases`

| Colonne | Règle |
|---|---|
| `Id` | Identifiant de la base. |
| `Name` | Obligatoire et unique, sans tenir compte des majuscules. |
| `Description` | Facultative. |
| `ContributionId` | Contribution qui sait lire les paramètres de connexion. |
| `ProtectedConnectionSettings` | Paramètres de connexion protégés, sans être interprétés. |
| `ConnectionSettingsJson` | Paramètres lisibles des premières versions. Vide après le démarrage. |
| `IsAnalyzed` | Vrai lorsque la structure est enregistrée. Distingue une base sans table d’une base jamais analysée. |
| `LastAnalyzedAt` | Fin de la dernière analyse réussie, en temps universel. Vide pour une base analysée avant l’ajout de cette colonne. |
| `LastOpenedAt` | Dernière ouverture par l’utilisateur, en temps universel. Vide avant l’ajout de cette colonne : la page d’accueil trie alors selon `LastAnalyzedAt`. |

Seul le module connaît le format des paramètres de connexion. Les migrations n’y touchent pas : un module qui change son format doit continuer à lire l’ancien.

### Protection des connexions

Les paramètres peuvent contenir un mot de passe. `DatabaseRepository` protège donc le texte entier avant de l’enregistrer, quel que soit le module. Il utilise le contrat `ITextProtection`, implémenté par le projet `TextProtectionWindows` avec la protection des données de Windows (DPAPI).

- Seul le compte Windows qui a enregistré la connexion peut la relire, sur le même ordinateur. Un autre programme lancé par ce compte le peut aussi.
- Une connexion illisible n’empêche pas d’utiliser les autres bases. Elle est signalée dans le journal. Ses paramètres sont alors `null`, mais `ContributionId` reste connu : l’utilisateur peut les saisir de nouveau avec le crayon, sans perdre l’analyse.
- Au démarrage, `ApplicationStorage` protège les paramètres enregistrés par les premières versions, puis vide l’ancienne colonne. La copie `.bak` faite avant la mise à jour garde l’ancien texte.

SQLite ignore la casse des lettres sans accent seulement. `DatabaseNaming` compare donc aussi les noms, accents compris, pour la proposition et avant l’enregistrement.

`DatabaseDto` représente une ligne de la table. `DatabaseAdapter` la convertit en `IDatabase` avec `IEntityFactory`. Le domaine ne dépend donc pas d’Entity Framework.

### Retrait d’une base

`DeleteAsync` retire la base de l’application avec sa structure, ses perspectives et ses favoris. La vraie base n’est jamais touchée. L’opération est définitive.

## Structure des bases

| Table | Contenu | Unicité |
|---|---|---|
| `Schemas` | Les schémas d’une base. | Nom dans la base |
| `Tables` | Les tables d’un schéma et le nom de leur clé primaire. | Nom dans le schéma |
| `Columns` | Les colonnes d’une table : type, valeur nulle acceptée et rang dans la clé primaire. | Nom dans la table |
| `ForeignKeys` | Les clés étrangères d’une table et la table référencée. | Nom dans la table |
| `ForeignKeyColumns` | Les paires de colonnes d’une clé étrangère. | Rang dans la clé |
| `Views` | Les vues d’un schéma et leur texte SQL. | Nom dans le schéma |
| `ViewColumns` | Les colonnes d’une vue : type et valeur nulle acceptée. | Nom dans la vue |
| `ViewDependencies` | Les tables, les vues et les fonctions utilisées par une vue. | Rang dans la vue |
| `StoredProcedures` | Les procédures stockées d’un schéma et leur texte SQL. | Nom dans le schéma |
| `StoredProcedureDependencies` | Les tables, les vues, les procédures et les fonctions utilisées par une procédure. | Rang dans la procédure |
| `ProcedureParameters` | Les paramètres d’une procédure : type et sens. | Nom dans la procédure |
| `Functions` | Les fonctions d’un schéma et leur texte SQL. | Nom dans le schéma |
| `FunctionDependencies` | Les tables, les vues et les fonctions utilisées par une fonction. | Rang dans la fonction |

La colonne `Position` conserve l’ordre reçu du module. Supprimer une base supprime toute sa structure.

`SaveStructureAsync` enregistre la structure en une seule transaction : elle est complète ou absente. Une nouvelle structure remplace la précédente et la date de l’analyse. Un échec ou un arrêt ne change ni l’une ni l’autre. `StructureDtoAdapter` et `StructureAdapter` la convertissent dans les deux sens. Les clés étrangères sont converties après toutes les tables, car une table peut se référencer elle-même ou faire partie d’un cycle.

Une base analysée avec une version sans vues ni procédures garde ses tables. Ses vues et ses procédures sont absentes jusqu’à une nouvelle analyse. De même, `AreDependenciesKnown` vaut faux pour les vues analysées avant l’ajout de `ViewDependencies` et les procédures analysées avant l’ajout de `StoredProcedureDependencies` : leurs tables sont inconnues jusqu’à une nouvelle analyse. Si l’analyse n’a pas pu lire ces tables, `DependenciesError` contient la raison.

Dans ces trois tables de dépendances, `UsedColumns` contient les noms des champs utilisés dans la table référencée, en JSON. Il est vide (`NULL`) si la liste n’est pas complète. `AreColumnsSearched` vaut faux pour une analyse faite avant l’ajout de ces colonnes.

Une base analysée avant l’ajout de `Functions` n’a pas de fonctions. Une vue ou une procédure qui en utilise garde ses autres tables, mais il lui manque celles des fonctions jusqu’à une nouvelle analyse. L’application ne le signale pas.

Le texte SQL d’une vue, d’une procédure ou d’une fonction est enregistré tel quel. Il n’est pas chiffré, contrairement aux paramètres de connexion.

`GetTableCountsAsync` compte les tables sans charger les structures.

## Perspectives

| Table | Contenu | Unicité |
|---|---|---|
| `Perspectives` | Les perspectives d’une base. | Nom dans la base, sans tenir compte des majuscules |
| `PerspectiveTables` | Les tables d’une perspective, dans l’ordre choisi. | Schéma et nom dans la perspective |
| `PerspectiveFavoriteColumns` | Les champs favoris d’une perspective, même ceux d’une table qui l’a quittée. | Schéma, table et colonne dans la perspective |

Une table est enregistrée par son schéma et son nom, sans lien vers `Tables`, car chaque analyse remplace la structure. Une table disparue reste donc dans la perspective et revient si elle existe de nouveau. Supprimer une base supprime ses perspectives, et supprimer une perspective supprime ses favoris.

## Favoris

La table `FavoriteColumns` contient les champs favoris d’une base, uniques par schéma, table et colonne. Ils sont enregistrés par leurs noms, pour la même raison que les tables des perspectives, et reviennent aussi avec leur colonne. Supprimer une base supprime ses favoris.

## Modifier le modèle

Chaque changement d’une classe enregistrée demande une migration. Depuis `Code/DezignBaillies` :

```powershell
dotnet tool restore
```

```powershell
dotnet ef migrations add NameOfTheChange --project src/Infrastructure/PersistenceSqlite
```

Relire ensuite le fichier créé dans `EF/Migrations`. Une migration déjà livrée ne doit plus être modifiée.

Le test `EveryModelChangeHasItsMigration` échoue si une migration manque.
