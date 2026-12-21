# Stress test técnico

Objetivo do GDD (Fase 0): "300 agentes navegando num escritório de teste, com meta de FPS a definir no hardware-alvo".

## Como rodar

```powershell
.\Scripts\Build-Windows.ps1 -Configuration Development   # gera Build\Windows\FiscalTycoon.exe
.\Scripts\Run-StressTest.ps1                             # 300 agentes, 5 s de aquecimento, 30 s de medição, 1920x1080
.\Scripts\Run-StressTest.ps1 -Agents 1000 -DurationSeconds 60 -MinFps 60
```

O executável recebe `--stress-test` e opções `--stress-agents`, `--stress-warmup`, `--stress-duration`,
`--stress-min-fps`, `--stress-report` e `--stress-screenshot`. O teste precisa de renderização real, então não use
`-nographics`. A janela abre na tela secundária, se houver. Relatório JSON, log do jogo e captura de tela ficam em `Logs\stress-<data>\`.

**Sempre olhe a captura.** Na primeira execução sob URP, os números saíram normais, mas a cena inteira estava
magenta (shader ausente). Só a imagem mostrou o problema.

## O que o teste faz

`Assets/_Project/Bootstrap/StressTestRunner.cs`:

- Monta um escritório procedural de 64 × 44 m: paredes externas, divisória central com três portas de 3 m,
  48 mesas e 3 pontos de convivência. São 51 destinos no total.
- Usa materiais URP Lit de protótipo de `Assets/_Project/Resources/Materials`. Reprova se faltar algum ou se
  o shader não for suportado.
- Gera o NavMesh em runtime (`NavMeshSurface`, geometria de colliders, AI Navigation 2.0.17).
- Cria N agentes (`NavMeshAgent`, raio 0,35 m, 1,4 a 2,0 m/s, desvio RVO de qualidade média). Cada um vai até
  um destino aleatório, fica 1 a 4 s "trabalhando" e escolhe outro. O seed é fixo, então a rota é reproduzível.
- Desliga o vsync, descarta o aquecimento, registra o frame time de cada frame e captura a tela depois da medição.
- Só aprova se todos os agentes nascerem no NavMesh, nenhum tiver caminho inválido, houver chegadas aos
  destinos e, quando `-MinFps` for informado, o FPS médio atingir o mínimo.

## Resultado atual: URP (2026-12-20)

Build Development (Mono), Unity 6000.7.1f1, URP 17.7.0 (`URP_PC`: HDR, MSAA 4×, sombras do sol até 60 m),
Direct3D 12, janela 1920×1080, vsync desligado. Hardware de desenvolvimento: Intel Core i5-12400F (12 threads),
NVIDIA GeForce RTX 3060, 16 GB de RAM.

| Agentes | FPS médio | 1% low | Mediana | p95 | p99 | Máx | Chegadas | Caminho inválido |
|---|---|---|---|---|---|---|---|---|
| 300 | 392,6 | 198,0 | 2,20 ms | 3,82 ms | 4,76 ms | 6,20 ms | 390 | 0 |
| 1000 | 257,9 | 178,5 | 3,81 ms | 4,94 ms | 5,42 ms | 6,21 ms | 944 | 0 |

NavMesh gerado em 36 ms. Conferi a captura: a cena renderiza certo (paredes, portas, mesas, agentes e sombras).
Os logs do jogo não tiveram exceções nem erros de shader ou de NavMesh. "Nunca chegaram" são agentes que, em
35 s, ainda estavam na primeira rota, longa ou congestionada nas portas. Isso não é falha de navegação.

### Histórico: Built-in RP (mesmo dia, antes da migração)

300 agentes a 800,9 FPS (1% low 240,9) e 1000 agentes a 320,1 (1% low 196,7). Essa execução não tinha captura,
então a renderização nunca foi conferida por imagem, e as configurações de sombra e MSAA eram as padrão do Built-in.
**Não compare os dois números como custo do URP**: as configurações de qualidade são diferentes.

## Leitura e limitações

- Navegação e desvio para 300 agentes não são gargalo nesse hardware: com URP, sobra margem de mais de 6× sobre 60 FPS.
- **Não é uma medição do jogo final.** A cena usa primitivas sem texturas, sem animação de personagens, sem UI
  e sem a simulação de negócio rodando junto. O custo real vai vir de arte, animação (skinning de 300
  personagens) e UI.
- Medido numa máquina de desenvolvimento, não num hardware-alvo mínimo. A meta de FPS segue em aberto. Proposta:
  60 FPS médios e 1% low ≥ 45 em 1080p numa GPU de entrada (classe GTX 1650), com `-MinFps 60` no script.
- Todos os níveis de qualidade usam o mesmo asset `URP_PC`. Ainda faltam assets por nível (sombras e MSAA menores
  em Low/Very Low).
