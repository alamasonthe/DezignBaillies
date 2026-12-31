# Proposition d’interface — Désign’Baillies

[Essayer la maquette autonome](Interface.html)

## Un onglet représente une vue

La connexion fournit le catalogue des objets. Chaque vue conserve son propre choix de tables et de colonnes, ses positions, son zoom et sa sélection. Deux vues peuvent partager la même connexion. Les onglets portent le nom de la base et celui de la vue pour distinguer deux schémas similaires.

Pour comparer les ventes et la facturation, ouvrir Ventes puis Comparer. Cliquer sur le titre d’un volet pour le rendre actif. Choisir ensuite un onglet remplace le contenu de ce volet. Les deux panneaux latéraux suivent le volet actif. L’icône de copie à droite des onglets crée une variante indépendante et ouvre la comparaison.

- **Explorateur à gauche.** Cliquer sur une base pour consulter ses propriétés. Rechercher une table par son nom. La case contrôle sa présence dans la vue. La recherche filtre uniquement la liste.
- **Diagramme au centre.** Les relations suivent les tables visibles. Les indications 1 et N restent lisibles sans dépendre de la couleur. Le mode Clés seules est temporaire et conserve le choix des colonnes. Les deux boutons latéraux de la barre d’outils replient les panneaux.
- **Propriétés à droite.** Cliquer sur une table, puis sur une colonne pour descendre dans les métadonnées. Ajouter les voisines étend la vue d’un seul niveau. Les opérations portent uniquement sur la représentation du schéma.
- **Paramètres et connexions.** La maquette propose le thème sombre et une connexion simulée.
