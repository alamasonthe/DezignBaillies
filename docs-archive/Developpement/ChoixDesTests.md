# Choisir les tests

Les tests dépendent de ce qui change. Un test réussi n’est pas relancé si rien de ce qu’il couvre n’a changé.

| Changement | Vérification |
|---|---|
| Texte, libellé, icône | Compilation, et les tests qui vérifient ce texte |
| Documentation seule | Aucun test |
| Utilisation d’une couleur qui existe déjà dans le thème | Compilation et un seul regard. Aucun projet de test, pas de trois thèmes |
| Disposition ou comportement d’un écran | Tests de l’interface, et un regard sur cet écran dans un seul thème |
| Règle du domaine | Tests du domaine et des projets qui utilisent cette règle |
| Module d’une base de données | Tests de ce module seulement, avec son vrai moteur |
| Contrat, persistance | Tests des projets qui en dépendent |
| Migration | La même chose, et la mise à jour d’une copie de la base de l’application |

## Vérifications plus larges

- **Trois thèmes** : seulement si une couleur de la palette ou un style partagé est créé ou modifié, ou pour un nouveau type de contrôle.
- **Petite fenêtre** : seulement si la disposition d’une page change.
- **Tous les tests** : une fois avant une fusion dans `dev` ou `main`, si le code a changé depuis la dernière fois.

En cas de doute, choisir la vérification la plus petite qui peut montrer l’erreur.
