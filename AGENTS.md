# Consignes du projet Désign'Baillies

Sauf indication contraire de l’utilisateur, les éléments créés dans le projet doivent être modifiables.

- Déclarer toutes les propriétés avec un getter et un setter accessibles au même niveau que la propriété. En C#, utiliser `get; set;` dans les contrats et les propriétés automatiques.
- Exposer des collections modifiables. Utiliser `IList<T>` lorsque le contrat expose une liste ordonnée.
- Éviter les déclarations et mécanismes qui imposent la lecture seule, notamment `readonly`, `const` et les accesseurs `init`.
