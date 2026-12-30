# Base de données de l’application

L’application enregistre ses données dans un fichier SQLite, avec Entity Framework Core. Tout le code se trouve dans le projet `Infrastructure/PersistenceSqlite`, dont le nom indique la technologie. Seul Bootstrap référence ce projet. Les autres ne connaissent que ses contrats, dans `DezignBaillies.Contracts/Persistence` :

- `IApplicationStorage` prépare la base.
- `IDatabaseRepository` lit et enregistre les bases et leur connexion.
- `IDatabaseStructureRepository` lit et enregistre la structure de chaque base, avec la date de son analyse.
- `IDisplayModelRepository` lit les modèles d’affichage, change celui d’une base et enregistre ses réglages.
- `IPerspectiveRepository` lit et enregistre les perspectives du modèle utilisé par une base.
- `IFavoriteRepository` lit et enregistre les champs favoris de ce modèle.

Le chemin du fichier est le paramètre `DatabasePath`.

## Organisation du projet

| Emplacement | Contenu |
|---|---|
| Racine | Les classes qui implémentent les contrats : `ApplicationStorage`, `DatabaseRepository`, `DatabaseStructureRepository`, `DisplayModelRepository`, `PerspectiveRepository` et `FavoriteRepository`. |
| `Dtos` | Les classes enregistrées, une par table. Leur nom se termine par `Dto`. |
| `Adapters` | La conversion entre les DTO et le domaine. |
| `Protection` | Le chiffrement des textes SQL dans les DTO. |
| `EF` | La création et la mise à jour de la base : `ApplicationDbContext`, `DatabaseUpdater`, `SavedTextUpdater` et `DesignTimeDbContextFactory`. |
| `EF/Migrations` | L’historique du modèle, une migration par changement. |

## Changer de technologie

1. Créer un projet à côté de `PersistenceSqlite`, nommé selon sa technologie, par exemple `PersistencePostgreSql`.
2. Y implémenter `IApplicationStorage`, `IDatabaseRepository`, `IDatabaseStructureRepository`, `IDisplayModelRepository`, `IPerspectiveRepository` et `IFavoriteRepository`.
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
| `ProtectedTextKey` | Clé des textes SQL de la structure, protégée par Windows. Vide si la base n’a jamais été analysée. |
| `IsAnalyzed` | Vrai lorsque la structure est enregistrée. Distingue une base sans table d’une base jamais analysée. |
| `LastAnalyzedAt` | Fin de la dernière analyse réussie, en temps universel. Vide pour une base analysée avant l’ajout de cette colonne. |
| `LastOpenedAt` | Dernière ouverture par l’utilisateur, en temps universel. Vide avant l’ajout de cette colonne : la page d’accueil trie alors selon `LastAnalyzedAt`. |

Seul le module connaît le format des paramètres de connexion. Les migrations n’y touchent pas : un module qui change son format doit continuer à lire l’ancien.

### Protection des connexions

Les paramètres peuvent contenir un mot de passe. `DatabaseRepository` protège donc le texte entier avant de l’enregistrer, quel que soit le module. Il utilise le contrat `ITextProtection`, implémenté par le projet `TextProtectionDpapi` avec la protection des données de Windows (DPAPI).

- Seul le compte Windows qui a enregistré la connexion peut la relire, sur le même ordinateur. Un autre programme lancé par ce compte le peut aussi.
- Une connexion illisible n’empêche pas d’utiliser les autres bases. Elle est signalée dans le journal. Ses paramètres sont alors `null`, mais `ContributionId` reste connu : l’utilisateur peut les saisir de nouveau avec le crayon, sans perdre l’analyse.
- Au démarrage, `ApplicationStorage` protège les paramètres enregistrés par les premières versions, puis vide l’ancienne colonne. La copie `.bak` faite avant la mise à jour garde l’ancien texte.

SQLite ignore la casse des lettres sans accent seulement. `DatabaseNaming` compare donc aussi les noms, accents compris, pour la proposition et avant l’enregistrement.

`DatabaseDto` représente une ligne de la table. `DatabaseAdapter` la convertit en `IDatabase` avec `IEntityFactory`. Le domaine ne dépend donc pas d’Entity Framework.

### Retrait d’une base

`DeleteAsync` retire la base de l’application avec sa structure. Son modèle d’affichage est supprimé aussi, sauf si une autre base l’utilise. La vraie base n’est jamais touchée. L’opération est définitive.

## Structure des bases

| Table | Contenu | Unicité |
|---|---|---|
| `Schemas` | Les schémas d’une base. | Nom dans la base |
| `Tables` | Les tables d’un schéma et le nom de leur clé primaire. | Nom dans le schéma |
| `Columns` | Les colonnes d’une table : type, valeur nulle acceptée, rang dans la clé primaire, valeur par défaut, calcul et numérotation automatique. | Nom dans la table |
| `ForeignKeys` | Les clés étrangères d’une table, la table référencée et les actions `ON DELETE` et `ON UPDATE`. | Nom dans la table |
| `ForeignKeyColumns` | Les paires de colonnes d’une clé étrangère. | Rang dans la clé |
| `Indexes` | Les index créés sur une table ou sur une vue, jamais sur les deux. | Nom dans la table ou la vue |
| `IndexColumns` | Les colonnes ou les expressions d’un index, et leur sens. | Rang dans l’index |
| `UniqueConstraints` | Les contraintes d’unicité d’une table. | Nom dans la table |
| `UniqueConstraintColumns` | Les colonnes d’une contrainte d’unicité. | Rang dans la contrainte |
| `CheckConstraints` | Les contraintes `CHECK` d’une table et leur expression. | Nom dans la table |
| `Triggers` | Les triggers d’une table ou d’une vue, jamais des deux : moment, événements, état et texte SQL. | Nom dans la table ou la vue |
| `StructureReadings` | Ce que l’analyse a pu lire, pour chaque sorte d’objet. | Sorte dans la base |
| `SpecificKinds` | Les sortes d’objets propres à un moteur : leurs noms et ce que l’analyse a pu lire. | Nom dans la base |
| `SpecificObjects` | Les objets de ces sortes : propriétés en JSON et texte SQL. Un objet peut être contenu dans une table ou une vue, jamais dans les deux. | Aucune |
| `Views` | Les vues d’un schéma et leur texte SQL. | Nom dans le schéma |
| `ViewColumns` | Les colonnes d’une vue : type et valeur nulle acceptée. | Nom dans la vue |
| `ViewDependencies` | Les tables, les vues et les fonctions utilisées par une vue. | Rang dans la vue |
| `StoredProcedures` | Les procédures stockées d’un schéma et leur texte SQL. | Nom dans le schéma |
| `StoredProcedureDependencies` | Les tables, les vues, les procédures et les fonctions utilisées par une procédure. | Rang dans la procédure |
| `ProcedureParameters` | Les paramètres d’une procédure : type et sens. | Nom dans la procédure |
| `Functions` | Les fonctions d’un schéma et leur texte SQL. | Nom dans le schéma |
| `FunctionDependencies` | Les tables, les vues et les fonctions utilisées par une fonction. | Rang dans la fonction |

La colonne `Position` conserve l’ordre reçu du module. Supprimer une base supprime toute sa structure.

`IDatabaseStructureRepository.SaveAsync` enregistre la structure en une seule transaction : elle est complète ou absente. Une nouvelle structure remplace la précédente et la date de l’analyse. Un échec ou un arrêt ne change ni l’une ni l’autre. `StructureDtoAdapter` et `StructureAdapter` la convertissent dans les deux sens. Les clés étrangères sont converties après toutes les tables, car une table peut se référencer elle-même ou faire partie d’un cycle.

Une base analysée avec une version sans vues ni procédures garde ses tables. Ses vues et ses procédures sont absentes jusqu’à une nouvelle analyse. De même, `AreDependenciesKnown` vaut faux pour les vues analysées avant l’ajout de `ViewDependencies` et les procédures analysées avant l’ajout de `StoredProcedureDependencies` : leurs tables sont inconnues jusqu’à une nouvelle analyse. Si l’analyse n’a pas pu lire ces tables, `DependenciesError` contient la raison.

Dans ces trois tables de dépendances, `UsedColumns` contient les noms des champs utilisés dans la table référencée, en JSON. Il est vide (`NULL`) si la liste n’est pas complète. `AreColumnsSearched` vaut faux pour une analyse faite avant l’ajout de ces colonnes.

Une base analysée avant l’ajout de `Functions` n’a pas de fonctions. Une vue ou une procédure qui en utilise garde ses autres tables, mais il lui manque celles des fonctions jusqu’à une nouvelle analyse. L’application ne le signale pas.

### Objets communs et objets propres à un moteur

Un objet qui existe dans SQL Server, PostgreSQL et SQLite a sa propre classe et sa propre table, avec seulement les propriétés vraies pour les trois. Ce qui n’existe que dans certains moteurs, par exemple les colonnes incluses d’un index ou les contraintes `EXCLUDE`, n’y a pas sa place.

Un objet propre à certains moteurs, par exemple une séquence, est dans la table générique `SpecificObjects`. Ses propriétés sont en JSON dans une seule colonne : elles sont toujours lues ensemble et jamais recherchées. Les détails propres à un moteur sur un objet commun, par exemple les colonnes incluses d’un index, sont enregistrés de la même façon, dans la colonne `SpecificProperties` de cet objet. Ceux de la clé primaire sont dans `Tables.PrimaryKeyProperties`. `Tables.CreatedFor` contient le nom de la table complétée, si la base a créé la table et choisi son nom.

- **Contrainte d’unicité et index unique.** Ce sont deux objets : la contrainte est une règle de la table, l’index est créé à part. L’index interne d’une clé primaire ou d’une contrainte n’est donc pas dans `Indexes`.
- **Nom absent.** SQLite ne donne pas le nom des contraintes d’unicité. `Name` vaut alors `NULL`.
- **Nom créé par le moteur.** `IsNameGenerated` vaut `NULL` si le moteur ne le dit pas, ce qui est le cas de PostgreSQL. Un nom créé par SQL Server change d’une base à l’autre : une comparaison doit donc l’ignorer.

### Absent ou non lu

Une liste vide ne suffit pas pour dire qu’il n’y a rien. `StructureReadings` donne la réponse pour chaque valeur de `StructureKindEnum` :

| État | Sens |
|---|---|
| `Complete` | Tout a été lu. Une liste vide veut dire « aucun ». |
| `Partial` | Il manque des objets ou des détails. `Reason` dit pourquoi. |
| `NotRead` | Rien n’a été lu. `Reason` dit pourquoi. |
| Aucune ligne | L’analyse est plus ancienne que ces objets. Il faut relancer **Analyze**. |

Pour les objets propres à un moteur, `SpecificKinds` contient l’état et la raison de chaque sorte.

Une comparaison ne doit donc jamais conclure « identique » pour une sorte d’objet qui n’est pas `Complete` des deux côtés.

### Protection des textes SQL

Aucun texte SQL n’est lisible dans le fichier. `StructureTextProtection` contient la seule liste des textes chiffrés. Elle les chiffre dans les DTO avant l’enregistrement et les déchiffre après la lecture.

| Chiffré | Lisible |
|---|---|
| Texte des vues, des procédures, des fonctions, des triggers, des index et des objets propres à un moteur | Noms, car ils sont recherchés et uniques |
| Expressions des valeurs par défaut, des calculs, des contraintes `CHECK`, des filtres et des champs d’index | Types, positions et liens |
| Toutes les valeurs des propriétés propres à un moteur, car un module n’est pas obligé de dire lesquelles sont du SQL | Noms de ces propriétés |
| `DependenciesError`, car le message du moteur peut citer le SQL | `Reason`, car les modules y mettent leurs propres phrases |

- **Méthode.** Chaque analyse a sa propre clé AES-GCM, tirée au hasard. Seule cette clé est protégée par Windows avec `ITextProtection`, comme une connexion. Protéger chaque texte par Windows ajoutait environ 0,6 seconde à la lecture d’une base de 318 tables. Avec une clé, la différence est d’environ 10 millisecondes.
- **Textes illisibles.** Si le fichier vient d’un autre compte ou d’un autre ordinateur, les textes valent `null` et `IDatabaseStructure.TextsError` dit pourquoi. Les états de lecture concernés deviennent `Partial`. Les tables et les diagrammes marchent toujours. Une comparaison ne conclut pas « identique » et aucun script de migration n’est écrit. **Analyze** crée une nouvelle clé.
- **Bases des versions précédentes.** Au démarrage, `SavedTextUpdater` chiffre leurs textes, une transaction par base. Après une interruption, le démarrage suivant continue.
- **Espace libre du fichier.** SQLite y garde les textes remplacés. `VACUUM` les retire ensuite, avec ceux des anciennes connexions. `PRAGMA user_version` vaut alors 1. Si un autre programme utilise le fichier, l’application démarre quand même et réessaie la prochaine fois.
- **Copies `.bak`.** Elles gardent les textes lisibles des versions précédentes. L’application ne les supprime pas.

`GetTableCountsAsync` compte les tables sans charger les structures.

## Modèles d’affichage

La table `DisplayModels` contient les modèles, qui possèdent les perspectives et les favoris. À l’écran, un modèle s’appelle **Display settings**. La colonne `Settings` contient en JSON la disposition, les types, les marques et les champs montrés, ou rien tant que l’utilisateur ne les change pas. Une base a deux liens vers cette table :

- `OwnDisplayModelId` : son propre modèle, créé, renommé et retiré avec elle ;
- `DisplayModelId` : celui qu’elle utilise, le sien ou celui d’une autre base.

Les dépôts des perspectives et des favoris cherchent le modèle utilisé à chaque opération. Un modèle est supprimé quand aucun de ces liens ne le désigne plus. Deux modèles peuvent avoir le même nom : une nouvelle base peut reprendre celui d’une base retirée.

## Perspectives

| Table | Contenu | Unicité |
|---|---|---|
| `Perspectives` | Les perspectives d’un modèle d’affichage. | Nom dans le modèle, sans tenir compte des majuscules |
| `PerspectiveTables` | Les tables d’une perspective, dans l’ordre choisi. | Schéma et nom dans la perspective |
| `PerspectiveFavoriteColumns` | Les champs favoris d’une perspective, même ceux d’une table qui l’a quittée. | Schéma, table et colonne dans la perspective |

Une table est enregistrée par son schéma et son nom, sans lien vers `Tables`, car chaque analyse remplace la structure. Une table disparue reste donc dans la perspective et revient si elle existe de nouveau. Supprimer un modèle supprime ses perspectives, et supprimer une perspective supprime ses favoris.

## Favoris

La table `FavoriteColumns` contient les champs favoris d’un modèle d’affichage, uniques par schéma, table et colonne. Ils sont enregistrés par leurs noms, pour la même raison que les tables des perspectives, et reviennent aussi avec leur colonne. Supprimer un modèle supprime ses favoris.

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
