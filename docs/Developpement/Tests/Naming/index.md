# Nommage : sémantique, syntaxe, lexical

L’ISO/IEC 11179-5, Naming principles, distingue notamment trois sortes de règles pour un nom. Chacune pose une question différente sur le même nom.

| Principe | La question | Pour s’en souvenir | Nom correct | Nom refusé |
| --- | --- | --- | --- | --- |
| **Sémantique** | Chaque mot a-t-il un sens défini ? | Le sens | `DatabaseStructureRepository` | `DatabaseStructureStorage` : `Storage` n’est pas le terme défini |
| **Syntaxe** | Les mots sont-ils dans le bon ordre ? | L’ordre | `DatabaseStructureRepository` | `RepositoryStructureDatabase` : le suffixe se place à la fin |
| **Lexical** | Les mots sont-ils bien écrits ? | L’écriture | `DatabaseStructureRepository` | `databaseStructureRepository` : une classe commence par une majuscule |

## Sémantique

Chaque mot d’un nom appartient à un terme défini dans le [vocabulaire](../../../Vocabulaire/index.md). Les termes acceptés sont dans `Dictionary.txt`, un par ligne. Le pluriel d’un terme est accepté.

Vérifié par `SemanticTests`, dans le projet `NamingTests`, pour les noms de `Contracts` et d’`Application`. Un test ne voit pas un mot juste employé dans un mauvais sens : cela se vérifie à la relecture.

## Syntaxe

Un nom se compose d’un ou de plusieurs termes métier, suivis si besoin d’un [suffixe](../../../Vocabulaire/HexagonalArchitecture.md#suffixes) qui donne le rôle de la classe.

Vérifié à la relecture.

## Lexical

| Élément | Écriture | Exemple |
| --- | --- | --- |
| Type, propriété, méthode, événement | Commence par une majuscule | `DatabaseStructure` |
| Paramètre, variable | Commence par une minuscule | `tableId` |
| Champ privé | Commence par un souligné, puis une minuscule | `_settings` |
| Interface | Commence par `I` | `IDatabase` |
| Type générique | Commence par `T` | `TItem` |
| Énumération | Se termine par `Enum` | `ExportFormatEnum` |
| Méthode asynchrone que l’on peut attendre | Se termine par `Async` | `AnalyzeAsync` |

Vérifié par la compilation, avec les règles de nommage d’`.editorconfig`. Le suffixe `Async` se vérifie à la relecture dans les fichiers `.xaml.cs` et dans les view models cités par `.editorconfig`. Il n’est pas demandé dans les tests, dont le nom est une phrase.

## Lancer les tests

Depuis `Code/DezignBaillies` :

```powershell
dotnet test test/Naming/DezignBaillies.NamingTests
```
