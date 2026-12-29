# Comparer deux bases

L’écran répond à une question : qu’est-ce qui n’est pas pareil entre deux bases, par exemple celle de développement et celle de production ? Il ne modifie jamais les bases.

## Ouvrir l’écran

Dans le menu en haut à gauche, choisissez **Tools**, puis **Compare databases**. L’écran prend la place du diagramme. La flèche **Back** ramène au diagramme, resté tel quel.

## Choisir les deux bases

- **Reference** est la base qui sert de modèle. La base ouverte est proposée.
- **Compared with** est l’autre base. Seules les bases du même type sont proposées.
- Les deux flèches échangent les bases.
- La date de la dernière analyse est sous chaque base. **Analyze both** relit les deux structures.

La comparaison utilise les analyses enregistrées. La comparaison utilise les analyses enregistrées. Si une base a changé depuis, il faut la relire. On peut aussi le faire sans ouvrir la base : dans la liste des bases de la barre de titre, chaque ligne a un bouton **Analyze**.

## Lire le résultat

À gauche se trouvent seulement les différences, en trois niveaux :

1. une section par type d’objet : **Tables**, **Views**, etc., puis ce que toutes les bases n’ont pas, par exemple **Sequences** ou **Types** ;
2. une ligne par objet, toujours alignée de la même façon ;
3. sous une table, ce qui change dedans : champs, clés, index, contraintes et triggers.

Un décalage veut seulement dire « fait partie de ». Il ne dit rien sur la base. Le chevron replie ou déplie une section ou une table. Au clavier, les flèches gauche et droite font la même chose. Au départ, les sections sont ouvertes et les tables sont repliées. Une recherche ouvre tout ce qu’elle trouve.

Quand une table est choisie, ses différences sont aussi à droite. Un clic sur l’une d’elles l’ouvre.

Tous les nombres comptent des différences. Le total des sections est donc égal au total des cases cochées.

Le résultat est écrit à droite de chaque ligne. Une table présente dans les deux bases, mais dont le contenu change, n’a pas de résultat : son nombre de différences est entre parenthèses, après son nom.

| Résultat | Sens |
|---|---|
| **Only in** suivi du nom d’une base | L’objet existe seulement dans cette base |
| **Different** | L’objet existe dans les deux bases, mais il a changé |
| **Different (minor)** | Un détail sans effet sur les données, par exemple l’ordre des champs |
| **Cannot be compared** | Une des deux analyses n’a pas pu lire assez d’informations |

Les cases après **Show** montrent ou masquent chaque résultat. Un résultat sans aucun objet n’a pas de case. La recherche porte sur les noms et sur le type d’objet.

À droite se trouve la différence choisie, avec une colonne par base. Les valeurs qui changent sont en premier, sur un fond coloré. Pour une vue, une procédure, une fonction ou un trigger, les deux textes SQL sont côte à côte et défilent ensemble. Les lignes qui changent ont un trait à gauche.

## Limites

- Un objet renommé apparaît comme un objet en moins et un objet en plus.
- Les espaces et les retours à la ligne d’un texte SQL ne comptent pas. Les commentaires et les majuscules comptent.
- Les lignes de données ne sont ni lues ni comparées.
- Pour SQL Server, les séquences, les synonymes, les types, les triggers de la base et les partitions sont comparés. Pour PostgreSQL, ils ne le sont pas encore : l’écran le signale en bas de la liste.
- La valeur actuelle d’une séquence ne compte pas, car elle change à chaque utilisation.
- Certains détails des tables ne sont pas encore comparés et ne sont pas signalés, par exemple les colonnes incluses d’un index SQL Server.
- Les utilisateurs et les droits ne sont pas comparés.
- SQLite ne donne pas séparément les contraintes CHECK ni les calculs des colonnes. L’écran le signale en bas de la liste.
