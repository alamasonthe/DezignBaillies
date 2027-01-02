# Comparer deux bases

L’écran répond à une question : qu’est-ce qui n’est pas pareil entre deux bases, par exemple celle de développement et celle de production ? Pour SQL Server, il écrit aussi le script qui corrige ces différences. L’application ne modifie jamais les bases : elle n’exécute pas ce script.

## Ouvrir l’écran

Sur la page d’accueil, ou dans le menu en haut à gauche, choisissez **Compare databases**. L’écran prend la place de la page ouverte. Le bouton **Back** ramène au diagramme, resté tel quel.

## Choisir les deux bases

- **Reference** est la base qui sert de modèle. La base ouverte est proposée.
- **Compared with** est l’autre base. Seules les bases du même type sont proposées.
- Les deux flèches échangent les bases.
- La date de la dernière analyse est au-dessus de chaque base. Une erreur s’affiche sous la base, et l’ancienne analyse reste comparée.

La comparaison utilise les analyses enregistrées. À l’ouverture, et pour chaque nouvelle paire de bases, un message rappelle quand elles ont été lues. **Analyze both** relit les deux bases, et **Hide** cache le message. Le bouton **Analyze both** est ensuite en haut à droite. Pour relire une seule base, dans la liste des bases de la barre de titre, chaque ligne a un bouton **Analyze**.

Une analyse ancienne est toujours comparée. Si elle date d’une version de l’application qui lisait moins de types d’objets, le même message le dit.

## Lire le résultat

À gauche se trouvent seulement les différences, en trois niveaux :

1. une section par type d’objet : **Tables**, **Views**, etc., puis ce que toutes les bases n’ont pas, par exemple **Sequences** ou **Types** ;
2. une ligne par objet, toujours alignée de la même façon ;
3. sous une table, ce qui change dedans : colonnes, clés, index, contraintes et triggers.

Un décalage veut seulement dire « fait partie de ». Il ne dit rien sur la base. Le chevron replie ou déplie une section ou une table. Au clavier, les flèches gauche et droite font la même chose. Une seule section est ouverte à la fois, et les titres des autres restent visibles. Au départ, c’est la première, et les tables sont repliées. Une recherche ouvre tout ce qu’elle trouve.

Quand une table est choisie, ses différences sont aussi à droite, avec un résumé de chaque valeur dans les deux bases. Un clic sur l’une d’elles ouvre tous ses détails.

Tous les nombres comptent des différences. Le nombre en haut de la liste compte les différences affichées, par exemple « 5 of 32 differences » pendant une recherche.

Le résultat est écrit à droite de chaque ligne. Une table présente dans les deux bases, mais dont le contenu change, n’a pas de résultat : son nombre de différences est entre parenthèses, après son nom.

| Résultat | Sens |
|---|---|
| **Only in** suivi du nom d’une base | L’objet existe seulement dans cette base |
| **Different** | L’objet existe dans les deux bases, mais il a changé |
| **Different (minor)** | Un détail sans effet sur les données, par exemple l’ordre des colonnes |
| **Cannot be compared** | Une des deux analyses n’a pas pu lire assez d’informations |

Le bouton **Filter**, en haut de la liste, montre ou masque chaque résultat. Son menu reste ouvert pendant les choix. Le bouton dit combien de différences sont masquées, par exemple **Filter (3 hidden)**. Un résultat sans aucun objet n’est pas proposé. La recherche porte sur les noms et sur le type d’objet.

À droite se trouve la différence choisie, avec une colonne par base. Les lignes qui changent sont en premier, en rouge et en caractères plus épais. Les autres sont identiques, ou une des deux valeurs n’a pas pu être lue. Pour une vue, une procédure, une fonction ou un trigger, les deux textes SQL sont côte à côte et défilent ensemble. Les lignes qui changent ont un trait à gauche.

## Détails propres à SQL Server

Ces détails sont avec les autres valeurs de l’objet choisi :

| Objet | Détails comparés |
|---|---|
| Colonne | **Auto-increment start** et **step**, **Collation** si ce n’est pas celle de la base, **Calculation is stored** |
| Clé primaire, contrainte d’unicité | **Index kind** : clustered ou non |
| Index | **Index kind**, **Included columns**, **Enabled** |
| Clé étrangère, contrainte CHECK | **Enabled**, et **All the rows were checked** : « No » si des lignes ont pu être ajoutées sans contrôle |
| Table temporelle | **History table** et **Period columns** |

SQL Server choisit parfois le nom de la table d’historique. Ce nom ne compte pas comme une différence. Elle est alors reconnue par la table qu’elle complète.

## Détails propres à PostgreSQL

Les séquences, les types, les extensions et les triggers d’événement ont leur propre section. Les contraintes d’exclusion, les règles et les politiques d’accès aux lignes sont sous leur table.

| Objet | Détails comparés |
|---|---|
| Table | **Partition key**, **Partition of** et **Rows of the partition**, **Inherits from**, **Row security**, **Storage options**. **Safe after a crash** vaut « No » pour une table `UNLOGGED` |
| Colonne | **Auto-increment kind**, **start** et **step**, **Collation** si ce n’est pas celle du type, **Calculation is stored** |
| Clé et contrainte | **Can be checked later** (`DEFERRABLE`), **Included columns**, **NULL values are equal**, **MATCH**, **Enabled**, **All the rows were checked** |
| Index | **Index kind**, **Included columns**, **Can be used** |

La séquence d’une colonne auto-incrémentée est décrite avec cette colonne.

## Détails propres à SQLite

| Objet | Détails comparés |
|---|---|
| Table | **WITHOUT ROWID**, **STRICT**, **Virtual table** avec son module, **ON CONFLICT** de ses clés et contraintes, avec la règle concernée |
| Colonne | **Collation** si ce n’est pas `BINARY`, **Calculation is stored**, **ON CONFLICT** |
| Clé étrangère | **Can be checked later** |

## Préparer le script de migration

Le bouton **Create migration script from** *référence* **to** *base comparée* est sous la liste. Il ouvre un panneau à droite des détails, avec le script qui donne à cette base la structure de la référence. Pour corriger l’autre base, échangez d’abord les deux bases.

### Choisir les différences

Pendant que le script est ouvert, la liste a des cases à cocher. Tout est coché au départ. Une case agit aussi sur les lignes qu’elle contient. Une case avec un trait veut dire « une partie seulement ». Au clavier, la touche Espace change la case de la ligne choisie.

Le bas de la liste dit combien de différences sont dans le script. Ce nombre compte aussi celles que la recherche ou le filtre masque.

Si un choix ne peut pas marcher seul, le script le dit au lieu d’échouer. Par exemple, une clé étrangère vers une table qui n’a pas été cochée n’est pas créée, et la raison est écrite en haut du script.

### Lire, modifier et enregistrer

- Le script se modifie directement. Tant que vous n’y touchez pas, il suit vos choix.
- Un script modifié à la main n’est jamais remplacé sans votre accord. Un message dit s’il ne suit plus les derniers choix, et **Write again** en écrit un nouveau.
- Pour SQL Server, les erreurs de syntaxe sont soulignées. La souris montre le message, et **Show** va à la première erreur.
- **« No syntax error found »** parle seulement de l’écriture du SQL. Seul un essai prouve que le script marche.
- **Save** enregistre le script dans un fichier (aussi avec Ctrl+S), **Copy** le copie et **Close** ferme le panneau. Le nom proposé contient la référence, la base comparée et le jour, par exemple `Migration Dev Prod 20261230.sql`.

### Exécuter le script pour SQL Server

1. Sauvegardez la base.
2. Essayez d’abord le script sur une copie de la base.
3. Lisez le début du script : les risques de perte de données, puis les avertissements, puis ce qui n’est pas fait.
4. Exécutez-le avec SQL Server Management Studio ou `sqlcmd`, qui connaissent `GO`.
5. Vérifiez que le message **The whole script was run.** est à la fin.

Tout est dans une transaction. À la première erreur, tout est annulé. D’autres messages d’erreur peuvent suivre : seul le premier compte.

**Aucune suppression n’est faite par défaut.** Les suppressions de tables, de colonnes, de vues, etc., sont écrites en commentaire. Pour en faire une, retirez les `--` de ses lignes.

### Exécuter le script pour SQLite

1. Fermez les programmes qui utilisent la base, puis copiez son fichier.
2. Essayez d’abord le script sur cette copie.
3. Lisez le début du script, comme pour SQL Server.
4. Exécutez le script entier, en une fois, **en dehors d’une transaction**.
5. Vérifiez que le dernier résultat est **The whole script was run.**

SQLite sait changer peu de choses dans une table. Pour le reste, le script crée une nouvelle table, copie les lignes et remplace l’ancienne. Il garde tout ce que vous n’avez pas choisi de changer.

À la fin, le script enregistre tout ou annule tout. Si votre outil s’arrête à la première erreur, exécutez `ROLLBACK` ou fermez la connexion sans enregistrer. Si l’outil avait déjà ouvert une transaction, l’annulation concerne aussi ce qu’elle contenait.

Si une table à recréer a changé depuis son analyse, le script annule tout : relisez la base, puis refaites le script.

Le script ne modifie pas une table virtuelle, par exemple un index de recherche `fts5`. Une table recréée perd les commentaires de son texte SQL et les noms de ses clés. Il faut SQLite 3.26 ou plus récent.

### Exécuter le script pour PostgreSQL

1. Sauvegardez la base.
2. Essayez d’abord le script sur une copie de la base.
3. Lisez le début du script, comme pour SQL Server.
4. Exécutez le script entier, en une fois, **en dehors d’une transaction**, avec `psql` ou pgAdmin.
5. Vérifiez que le dernier résultat est **The whole script was run.**

Tout est dans une transaction. À la première erreur, tout est annulé. Si votre outil s’arrête à cette erreur, exécutez `ROLLBACK`. Si l’outil avait déjà ouvert une transaction, l’annulation ou l’enregistrement concerne aussi ce qu’elle contenait.

Les tables modifiées sont bloquées jusqu’à la fin : les programmes qui les utilisent attendent.

PostgreSQL ne modifie pas une colonne qu’une vue utilise. Le script supprime donc ces vues ou ces fonctions, puis les recrée. Elles perdent leurs droits, leur propriétaire et leurs commentaires. Un avertissement les cite.

Une nouvelle valeur d’une énumération ne peut pas être utilisée dans le même script. Le script le dit : exécutez-le, relisez la base, puis faites un deuxième script.

### Ce que le script ne sait pas

- Le script connaît seulement les deux analyses. Si une base a changé depuis, relisez-la avant.
- Un objet renommé est vu comme un nouvel objet et un ancien. Ses données ne sont pas déplacées. Pour une colonne qui a peut-être été renommée, la commande est proposée en commentaire.
- Une nouvelle colonne est ajoutée à la fin de la table, sauf si SQLite doit recréer la table.
- Pour SQL Server, un objet recréé perd les droits donnés dessus. Un avertissement le dit.
- Pour SQL Server, l’auto-incrément d’une colonne existante, les types de tables, les partitions et le début ou l’arrêt d’un historique ne sont pas modifiés. Le script les cite dans ce qui n’est pas fait.
- L’analyse de SQL Server ne lit pas la compression, les colonnes `SPARSE` ou masquées, l’ordre décroissant dans une clé primaire, les statistiques et les options `SET` d’une procédure. Le script ne peut donc pas en parler.
- Pour PostgreSQL, le découpage d’une table, les tables dont elle hérite, l’ordre des colonnes, le type de base d’un domaine et la suppression d’une valeur d’énumération ne sont pas modifiés. Le script les cite dans ce qui n’est pas fait.
- Pour PostgreSQL, une table distante et une fonction d’agrégation ne sont pas créées, car l’analyse ne lit pas tout leur texte.
- L’analyse de PostgreSQL ne lit pas les droits, les propriétaires, les commentaires, les espaces de stockage, les publications, les options d’une clé comme `fillfactor`, ni les états `ALWAYS` et `REPLICA` d’un trigger. Le script ne peut donc pas en parler.

## Limites

- Un objet renommé apparaît comme un objet en moins et un objet en plus.
- Les espaces et les retours à la ligne d’un texte SQL ne comptent pas. Les commentaires et les majuscules comptent.
- Les lignes de données ne sont ni lues ni comparées.
- Pour SQL Server, les séquences, les synonymes, les types, les triggers de la base et les partitions sont comparés, ainsi que les détails ci-dessus.
- Une base PostgreSQL ou SQLite analysée avec une ancienne version n’a pas les détails ci-dessus. L’écran le signale : il faut l’analyser de nouveau.
- La valeur actuelle d’une séquence et le dernier numéro d’une colonne auto-incrémentée ne comptent pas, car ils changent à chaque utilisation.
- Les utilisateurs et les droits ne sont pas comparés.
