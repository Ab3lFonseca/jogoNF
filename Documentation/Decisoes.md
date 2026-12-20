# Registro de decisões

| Data | Decisão | Alternativas consideradas | Motivo |
|---|---|---|---|
| 2026-12-19 | Unity 6 LTS + C# + URP | Godot 4 (C#), Unreal 5 | Interface de gestão densa, ecossistema de assets, tooling de IA; o núcleo em C# puro mitiga o risco de fornecedor |
| 2026-12-19 | Visão de deus + fundador como funcionário especial | Avatar controlável, híbrido | Menor custo, escala para dezenas de funcionários, padrão do gênero |
| 2026-12-19 | Só PC/Steam | Console, mobile | Interface densa com mouse; metas de performance realistas para dev solo |
| 2026-12-19 | Solo + Claude, sem verba para assets | Pacotes pagos | Restrição do projeto. Arte low-poly com paleta em atlas, assets CC0 verificados |
| 2026-12-19 | pt-BR + inglês no lançamento | Só pt-BR | Localização estruturada desde o início |
| 2026-12-19 | Realismo fiscal alto no conteúdo, abstrato na operação | Realismo leve | Diferencial do jogo sem virar burocracia |
| 2026-12-19 | Build Windows x64 executável + instalador Inno Setup obrigatórios | — | Requisito de entrega |
| 2026-12-19 | IL2CPP nas builds de release (proposta, aguarda confirmação) | Mono | Desempenho; não exige .NET na máquina do jogador |

## Achados do spike (Fase 0)

- 2026-12-20: o harness de balanceamento (3 seeds, 1 ano) mostrou que a configuração padrão está fácil demais. O MVP sai em ~17 dias úteis, o fundador fica ocioso a partir de fevereiro (backlog vazio), não há churn, bugs nem concorrência, e todas as seeds terminam o ano com caixa crescente. Corrigir na Fase 1: backlog contínuo (bugs, pedidos de cliente, Notas Técnicas), churn ligado à qualidade e à reputação, e custos que escalam.

- 2026-12-20: stress test de navegação (detalhes em `StressTest.md`). 300 agentes rodaram a 801 FPS médios (1% low 241) e 1000 agentes a 320 (1% low 197), numa i5-12400F com RTX 3060, em Development/Mono, no Built-in RP. Navegação não é gargalo; o risco de performance está em arte, animação e UI.
- 2026-12-20: o projeto Unity foi criado em batchmode sem template e estava no **Built-in Render Pipeline**, não em URP como decidido. Resolvido no mesmo dia (ver abaixo).

- 2026-12-20: **migração para URP feita** (URP 17.7.0). `UrpSetup` (Editor, batchmode) cria `Settings/Rendering/URP_PC` com o Universal Renderer, atribui nas Graphics Settings e nos 6 níveis de qualidade e verifica o estado salvo. O projeto não tinha materiais, shaders custom, PPv2, luz baked nem probes, então não havia nada a converter.
- 2026-12-20: achado da migração: `GameObject.CreatePrimitive` usa o material padrão do pipeline, que o stripping remove da build, e a cena saiu magenta. Regra: geometria criada em runtime usa material de projeto explícito (`Resources/Materials/Proto_*`), nunca o padrão. O stress test reprova se o material ou o shader faltar, e gera uma captura de tela que deve ser conferida.

## Pendentes
- Modelo comercial (sugestão: premium na Steam).
- Assets URP por nível de qualidade (hoje todos usam `URP_PC`).
- Meta de FPS no hardware-alvo mínimo (proposta: 60 FPS médios e 1% low ≥ 45 em 1080p, GPU classe GTX 1650).
- Confirmar IL2CPP para release e instalar o módulo e a carga C++ do Visual Studio.
