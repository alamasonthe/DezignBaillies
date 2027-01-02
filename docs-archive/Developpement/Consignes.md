# Consignes du projet Désign'Baillies

Sauf indication contraire de l’utilisateur, les éléments créés dans le projet doivent être modifiables.

- Déclarer toutes les propriétés avec un getter et un setter accessibles au même niveau que la propriété. En C#, utiliser `get; set;` dans les contrats et les propriétés automatiques.
- Exposer des collections modifiables. Utiliser `IList<T>` lorsque le contrat expose une liste ordonnée.
- Éviter les déclarations et mécanismes qui imposent la lecture seule, notamment `readonly`, `const` et les accesseurs `init`.

## Packages NuGet

Lors de chaque installation d’un package NuGet, vérifier les versions disponibles sur la source NuGet et installer par défaut la dernière version stable compatible avec le projet.

## Langue de l’application

Tous les textes de l’application, y compris les libellés d’accessibilité, les messages et les messages d’erreur, doivent être rédigés strictement en anglais. Tous les identifiants du code, notamment les noms de variables, de classes et d’objets, doivent également être strictement en anglais.

## Architecture et tests

Respecter les [règles d’architecture](Architecture.md) et les [conventions de nommage des tests](Tests.md).
