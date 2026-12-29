# Comparer deux bases

L’écran répond à une question : qu’est-ce qui n’est pas pareil entre deux bases, par exemple celle de développement et celle de production ? Il ne modifie jamais les bases.

## Ouvrir l’écran

Dans le menu en haut à gauche, choisissez **Tools**, puis **Compare databases**. L’écran prend la place du diagramme. La flèche **Back** ramène au diagramme, resté tel quel.

## Choisir les deux bases

- **Reference** est la base qui sert de modèle. La base ouverte est proposée.
- **Compared with** est l’autre base. Seules les bases du même type sont proposées.
- Les deux flèches échangent les bases.
- La date de la dernière analyse est au-dessus de chaque base. Le bouton **Analyze**, à côté de la base, relit sa structure. Une erreur s’affiche sous la base, et l’ancienne analyse reste comparée.

La comparaison utilise les analyses enregistrées. Si une base a changé depuis, il faut la relire. On peut aussi le faire sans ouvrir la base : dans la liste des bases de la barre de titre, chaque ligne a un bouton **Analyze**.

Une analyse ancienne est toujours comparée. Si elle date d’une version de l’application qui lisait moins de types d’objets, un message le dit au-dessus du résultat. **Analyze both** relit alors les deux bases, et la croix cache le message.

## Lire le résultat

À gauche se trouvent seulement les différences, en trois niveaux :

1. une section par type d’objet : **Tables**, **Views**, etc., puis ce que toutes les bases n’ont pas, par exemple **Sequences** ou **Types** ;
2. une ligne par objet, toujours alignée de la même façon ;
3. sous une table, ce qui change dedans : champs, clés, index, contraintes et triggers.

Un décalage veut seulement dire « fait partie de ». Il ne dit rien sur la base. Le chevron replie ou déplie une section ou une table. Au clavier, les flèches gauche et droite font la même chose. Au départ, les sections sont ouvertes et les tables sont repliées. Une recherche ouvre tout ce qu’elle trouve.

Quand une table est choisie, ses différences sont aussi à droite. Un clic sur l’une d’elles l’ouvre.

Tous les nombres comptent des différences. Le nombre en haut de la liste compte les différences affichées, par exemple « 5 of 32 differences » pendant une recherche.

Le résultat est écrit à droite de chaque ligne. Une table présente dans les deux bases, mais dont le contenu change, n’a pas de résultat : son nombre de différences est entre parenthèses, après son nom.

| Résultat | Sens |
|---|---|
| **Only in** suivi du nom d’une base | L’objet existe seulement dans cette base |
| **Different** | L’objet existe dans les deux bases, mais il a changé |
| **Different (minor)** | Un détail sans effet sur les données, par exemple l’ordre des champs |
| **Cannot be compared** | Une des deux analyses n’a pas pu lire assez d’informations |

Le bouton **Filter**, en haut de la liste, montre ou masque chaque résultat. Son menu reste ouvert pendant les choix. Le bouton dit combien de différences sont masquées, par exemple **Filter (3 hidden)**. Un résultat sans aucun objet n’est pas proposé. La recherche porte sur les noms et sur le type d’objet.

À droite se trouve la différence choisie, avec une colonne par base. Les lignes qui changent sont en premier, en rouge et en caractères plus épais. Les autres sont identiques, ou une des deux valeurs n’a pas pu être lue. Pour une vue, une procédure, une fonction ou un trigger, les deux textes SQL sont côte à côte et défilent ensemble. Les lignes qui changent ont un trait à gauche.

## Détails propres à SQL Server

Ces détails sont avec les autres valeurs de l’objet choisi :

| Objet | Détails comparés |
|---|---|
| Champ | **Auto-increment start** et **step**, **Collation** si ce n’est pas celle de la base, **Calculation is stored** |
| Clé primaire, contrainte d’unicité | **Index kind** : clustered ou non |
| Index | **Index kind**, **Included fields**, **Enabled** |
| Clé étrangère, contrainte CHECK | **Enabled**, et **All the rows were checked** : « No » si des lignes ont pu être ajoutées sans contrôle |
| Table temporelle | **History table** et **Period fields** |

SQL Server choisit parfois le nom de la table d’historique. Ce nom ne compte pas comme une différence. Elle est alors reconnue par la table qu’elle complète.

## Détails propres à PostgreSQL

Les séquences, les types, les extensions et les triggers d’événement ont leur propre section. Les contraintes d’exclusion, les règles et les politiques d’accès aux lignes sont sous leur table.

| Objet | Détails comparés |
|---|---|
| Table | **Partition key**, **Partition of** et **Rows of the partition**, **Inherits from**, **Row security**, **Storage options**. **Safe after a crash** vaut « No » pour une table `UNLOGGED` |
| Champ | **Auto-increment kind**, **start** et **step**, **Collation** si ce n’est pas celle du type, **Calculation is stored** |
| Clé et contrainte | **Can be checked later** (`DEFERRABLE`), **Included fields**, **NULL values are equal**, **MATCH**, **Enabled**, **All the rows were checked** |
| Index | **Index kind**, **Included fields**, **Can be used** |

La séquence d’un champ auto-incrémenté est décrite avec ce champ.

## Détails propres à SQLite

| Objet | Détails comparés |
|---|---|
| Table | **WITHOUT ROWID**, **STRICT**, **Virtual table** avec son module, **ON CONFLICT** de ses contraintes |
| Champ | **Collation** si ce n’est pas `BINARY`, **Calculation is stored**, **ON CONFLICT** |
| Clé étrangère | **Can be checked later** |

## Limites

- Un objet renommé apparaît comme un objet en moins et un objet en plus.
- Les espaces et les retours à la ligne d’un texte SQL ne comptent pas. Les commentaires et les majuscules comptent.
- Les lignes de données ne sont ni lues ni comparées.
- Pour SQL Server, les séquences, les synonymes, les types, les triggers de la base et les partitions sont comparés, ainsi que les détails ci-dessus.
- Une base PostgreSQL ou SQLite analysée avec une ancienne version n’a pas les détails ci-dessus. L’écran le signale : il faut l’analyser de nouveau.
- La valeur actuelle d’une séquence et le dernier numéro d’un champ auto-incrémenté ne comptent pas, car ils changent à chaque utilisation.
- Les utilisateurs et les droits ne sont pas comparés.
