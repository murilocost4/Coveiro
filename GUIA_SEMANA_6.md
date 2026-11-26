# Guia da Semana 6 — Área 1 (Casa da Viúva) e o chefe Viúva Morra

## O que mudou
- **Cena nova `Area1_CasaDaViuva`** (vira a primeira cena da build): cemitério com o altar inicial → caminho estreito com o Vigia → casa da Viúva (sala com o 2º altar) → **quarto do filho** (arena do chefe: berço no centro, velas nas paredes). Paredes do sul/oeste são baixas para a câmera isométrica enxergar dentro.
- **Viúva Morra** (chefe 1, IA no host):
  - Dorme ajoelhada ao lado do berço. Entrar no quarto acorda; o parceiro que ficou de fora é puxado para dentro e uma névoa fecha a porta.
  - **Fase 1:** golpe amplo com as mãos (aviso vermelho) e **grito** que apaga todas as velas por 5 s (acenda a lanterna).
  - **Fase 2 (50%):** chama 2 Espectros "filhos", fica mais rápida, alterna **teleporte** (some e aparece atrás de você) e **investida** em linha reta (esquive para o lado).
  - Vida zerada: ela **cai de joelhos**. Aperte **E** perto dela → **rito**: câmera aproxima, ela diz as últimas falas (legenda), o Coveiro a enterra, uma luz sobe. "ÂNCORA SEPULTADA" vai para o save: ela não volta mais.
- Barra de vida do chefe embaixo da tela; legendas de diálogo no HUD.
- Todos caídos ou descanso no altar: a Viúva volta a dormir com vida cheia (se ainda não foi sepultada).

## Passo a passo na Unity
1. Volte para a Unity e espere compilar.
2. **O Coveiro → 9. Criar a Área 1 (Casa da Viúva)**. Cria a cena, o prefab da Viúva (Prefabs/Chefes), os dados (Data/Chefes/ViuvaMorra — ajuste vida/dano/tempos ali) e o Animator Controller.
3. Antes de testar, no menu do jogo clique **Apagar progresso salvo** (o save da cena de teste usa os mesmos números de altar).
4. Play na cena Area1_CasaDaViuva.

## Dicas de teste
- **O** recarrega tudo (vida, frascos, óleo) — útil para chegar rápido no chefe.
- Para testar só a luta: descanse no altar da sala ("Vigília da Sala"); ao cair, você volta para a porta do quarto.
- Para ver a Viúva de novo depois de sepultada: apague o progresso no menu.

## Arquitetura (para explicar)
- `WidowBoss` (AI): máquina de estados com 12 estados, só no host; estado e fase vão por NetworkVariable de 1 byte. `BossData` (ScriptableObject) guarda todos os números e as falas.
- `WidowVisual`: cada PC anima sozinho a partir do estado (nada de animação pela rede).
- `BossArena` (World): limites, névoa, velas, túmulo — só lê o estado do chefe.
- O rito usa o mesmo sistema de interação dos altares (`IInteractable`).
- `NetworkPrefabRegistrar`: registra o Espectro para poder nascer durante a partida (host e convidado precisam da mesma lista).
