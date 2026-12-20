# Stress test técnico (Fase 0)

Objetivo do GDD: "300 agentes navegando num escritório de teste, com meta de FPS a definir no hardware-alvo".

## Como rodar

```powershell
.\Scripts\Build-Windows.ps1 -Configuration Development   # gera Build\Windows\FiscalTycoon.exe
.\Scripts\Run-StressTest.ps1                             # 300 agentes, 5 s de aquecimento, 30 s de medição, 1920x1080
.\Scripts\Run-StressTest.ps1 -Agents 1000 -DurationSeconds 60 -MinFps 60
```

O executável recebe `--stress-test` e opções `--stress-agents`, `--stress-warmup`, `--stress-duration`,
`--stress-min-fps` e `--stress-report`. O teste precisa de renderização real, então não use `-nographics`.
Relatório e log do jogo ficam em `Logs\stress-<data>\`.

## O que o teste faz

`Assets/_Project/Bootstrap/StressTestRunner.cs`:

- Monta um escritório procedural de 64 × 44 m: paredes externas, divisória central com três portas de 3 m,
  48 mesas e 3 pontos de convivência. São 51 destinos no total.
- Gera o NavMesh em runtime (`NavMeshSurface`, geometria de colliders, AI Navigation 2.0.17).
- Cria N agentes (`NavMeshAgent`, raio 0,35 m, 1,4 a 2,0 m/s, desvio RVO de qualidade média). Cada um vai
  até um destino aleatório, fica 1 a 4 s "trabalhando" e escolhe outro. O seed é fixo, então a rota é reproduzível.
- Desliga o vsync, descarta o aquecimento e registra o frame time de cada frame durante a medição.
- Só aprova se todos os agentes nascerem no NavMesh, nenhum tiver caminho inválido, houver chegadas aos
  destinos e, quando `-MinFps` for informado, o FPS médio atingir o mínimo.

## Resultado medido (2026-12-20)

Build Development (Mono), Unity 6000.7.1f1, **Built-in Render Pipeline**, Direct3D 12, janela 1920×1080, vsync desligado.
Hardware de desenvolvimento: Intel Core i5-12400F (12 threads), NVIDIA GeForce RTX 3060, 16 GB de RAM.

| Agentes | FPS médio | 1% low | Mediana | p95 | p99 | Máx | Chegadas | Caminho inválido |
|---|---|---|---|---|---|---|---|---|
| 300 | 800,9 | 240,9 | 1,13 ms | 2,09 ms | 3,24 ms | 10,57 ms | 397 | 0 |
| 1000 | 320,1 | 196,7 | 2,93 ms | 4,32 ms | 4,74 ms | 7,01 ms | 949 | 0 |

NavMesh gerado em 31 ms. Os logs do jogo não tiveram exceções nem erros de shader ou de NavMesh.
"Nunca chegaram" (21 com 300 agentes, 252 com 1000) são agentes que, em 35 s, ainda estavam na primeira rota,
longa ou congestionada nas portas. Isso não é falha de navegação.

## Leitura e limitações

- Navegação e desvio para 300 agentes não são gargalo nesse hardware: sobra margem de mais de 10× sobre 60 FPS.
- **Não é uma medição do jogo final.** A cena usa primitivas sem texturas, sem sombras de qualidade, sem
  animação de personagens, sem UI e sem a simulação de negócio rodando junto. O custo real vai vir de
  arte, animação (skinning de 300 personagens) e UI.
- Medido no Built-in Render Pipeline. O projeto ainda não foi migrado para URP (decisão registrada), então
  o teste deve ser repetido depois da migração.
- Medido numa máquina de desenvolvimento, não num hardware-alvo mínimo. A meta de FPS segue em aberto. Proposta:
  60 FPS médios e 1% low ≥ 45 em 1080p numa GPU de entrada (classe GTX 1650), com `-MinFps 60` no script.
- Não inspecionei visualmente a cena renderizada. A navegação foi verificada pelos números do relatório
  (chegadas e status dos caminhos), não por imagem.
