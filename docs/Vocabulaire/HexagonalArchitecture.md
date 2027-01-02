# Hexagonal architecture

## Suffixes

Un suffixe donne le rôle d’une classe. Il suit un terme métier, par exemple `SettingsRepository`. Le contrat d’une classe porte le même nom, précédé de `I`.

| Suffixe | Définition | Où on le trouve | Source |
| --- | --- | --- | --- |
| `Repository` | Donne accès aux objets du domaine qui sont conservés, sans dire où ni avec quelle technologie. | Contrats dans `Contracts` ; une réalisation par technologie dans `Infrastructure` | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf), Repositories |

[Retour au vocabulaire](index.md)
