# Créditos e licenças de terceiros

## Modelos 3D

| Pacote | Autor | Licença | Origem | Onde está no projeto |
|---|---|---|---|---|
| Furniture Kit | Kenney (www.kenney.nl) | CC0 1.0 (domínio público) | https://kenney.nl/assets/furniture-kit | `Source/Game/Assets/ThirdParty/Kenney/FurnitureKit` |
| Mini Characters | Kenney (www.kenney.nl) | CC0 1.0 (domínio público) | https://kenney.nl/assets/mini-characters | `Source/Game/Assets/ThirdParty/Kenney/MiniCharacters` |

A CC0 não exige atribuição e permite uso comercial e modificação. Mesmo assim, o crédito fica registrado aqui
e o `License.txt` original de cada pacote foi mantido na pasta dele.

Modificações feitas pelo projeto, por script (`Editor/Bootstrap/PresentationSetup.cs`), sem alterar os FBX:
- escala métrica e pivô na base;
- materiais URP com a paleta do jogo;
- telas de monitor com emissão;
- colisores para navegação;
- Animator compartilhado (idle, walk, sit, interact, emote).

## Fonte

| Fonte | Autor | Licença | Origem | Onde está no projeto |
|---|---|---|---|---|
| Inter 4.1 (Regular e SemiBold) | The Inter Project Authors | SIL OFL 1.1 | https://github.com/rsms/inter/releases/tag/v4.1 | `Source/Game/Assets/ThirdParty/Inter` |

A OFL permite uso comercial e distribuição junto com o jogo, mas não a venda da fonte sozinha. O aviso de copyright e a
licença precisam acompanhar o jogo distribuído: `Build-Windows.ps1` os copia para `Licenses/` na build.

## Pacotes Unity

| Pacote | Licença |
|---|---|
| Newtonsoft Json (com.unity.nuget.newtonsoft-json) | MIT (Json.NET) / Unity Companion License |
| Universal RP, AI Navigation, Test Framework | Unity Companion License |
