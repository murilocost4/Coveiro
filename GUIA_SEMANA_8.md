# Guia da Semana 8 — O jogo do menu aos créditos

## O que mudou
- **Três cenas ligadas:** `Hub_Capela` (é a cena do menu, a primeira da build) → `Area1_CasaDaViuva` → `Cripta_DoSino`.
  - Portões: no pátio da capela, "Ir para a Casa da Viúva"; na entrada da Área 1, "Voltar à capela"; na capela, a escada da cripta (fechada até a Viúva ser sepultada); na cripta, "Subir à capela".
  - O host troca a cena e o Netcode leva o convidado junto (NetworkSceneManager). Os dois aparecem no portão que leva de volta.
  - Rede, menu e HUD passam de uma cena para outra (`PersistAcrossScenes`). Cada cena ainda tem os seus, para dar Play direto em qualquer uma.
- **Capela (hub):** o **Guardião do Sino** conta o Ato I na primeira conversa. Depois da Viúva, oferece uma **bênção**: Pá Consagrada (+30% de dano) ou Lanterna de Vigília (+40 de óleo e luz mais larga). Quem escolher primeiro decide pela dupla. Pistas do twist: o **laço de fita** no banco e o **túmulo pequeno sem nome**, que a lanterna não ilumina.
- **Cripta:** galerias com inimigos e duas inscrições → arena com o sino suspenso.
- **Sombra do Coveiro (chefe final):** antes da luta, **conta a verdade** (o twist). Usa os golpes do jogador: combo de 3, golpe pesado com aviso vermelho e **esquiva para trás quando apanha duas vezes seguidas**. **Fase 2:** apaga toda a luz; ela só aparece sob a lanterna.
- **Final:** vencida, a Sombra se desfaz e a **corda do sino** aparece. Segure E: a Lia fala, o sino toca três vezes, as almas sobem e os **créditos** rolam. Depois volta ao menu.
- Progresso da dupla (âncoras, bênçãos, final) agora vai para o convidado também (bits num NetworkVariable).

## Passo a passo na Unity
1. Volte para a Unity e espere compilar.
2. **O Coveiro → 13. Recriar todas as cenas do jogo** (cria a cripta, refaz a Área 1 com o visual novo e cria a capela).
3. No menu do jogo, **Apagar progresso salvo**.
4. Abra **Hub_Capela** e dê Play.

## Roteiro de teste (atalho: tecla O recarrega vida, frascos e óleo)
1. Fale com o Guardião (E). Examine o banco e o túmulo pequeno.
2. Portão do pátio → Área 1 → sepulte a Viúva → "Voltar à capela".
3. Fale com o Guardião → escolha a bênção (clique ou teclas 1/2).
4. Escada da cripta → Sombra do Coveiro → corda do sino → créditos.
5. Repita com o Multiplayer Play Mode (Hospedar → código → Entrar) para ver os dois trocando de cena juntos.

## Arquitetura (para explicar)
- `BossBase` (AI): classe abstrata dos chefes. HUD, música, arena e altares só falam com ela (polimorfismo).
- `StoryDirector` (World): falas, escolha, troca de cena e final — tudo decidido no host e espelhado por RPC.
- `SceneGate`, `BellGuardian`, `Inscription` e `BellRope` são mais quatro `IInteractable`.
- `Progress` (World): nomes dos marcos no save ↔ bits na rede; também aplica os efeitos das bênçãos.
