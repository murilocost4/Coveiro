# Guia da Semana 5 — Altares de vigília, save, reanimar e HUD

## O que mudou
- **Altar de Vigília (checkpoint)**: chegue perto e aperte **E** (ou A no controle). Vida, frascos, óleo e stamina enchem, o parceiro caído levanta, os mortos-vivos voltam aos postos (os mortos se levantam do chão) e o progresso é salvo. Não dá para descansar com inimigos acordados por perto.
- **Caído e reanimar**: vida zerada = caído (não morre na hora; os inimigos te ignoram). O parceiro vai até você e **segura E** por 2,5 s, parado. Você levanta com 40% da vida.
- **Todos caídos**: "A VIGÍLIA FALHOU" e, depois de alguns segundos, os dois despertam no último altar em que descansaram, com o mundo resetado (souls-like). Jogando sozinho, isso acontece quando você cai.
- **Save em JSON**: o host salva o último altar, o tempo de jogo e "marcos" (âncoras sepultadas etc., para as próximas etapas). Ao hospedar de novo, todo mundo nasce no altar salvo. O menu mostra a última vigília e tem "Apagar progresso salvo" (clicar duas vezes).
- **HUD definitivo (uGUI)**: vida com "rastro" do dano, stamina, óleo, frascos, o parceiro no canto, a ação disponível embaixo (com barra ao segurar), avisos grandes no centro, tela vermelha quando cai, barra sobre inimigos feridos. **H** esconde a ajuda de controles.

## Passo a passo na Unity
1. Volte para a Unity e espere compilar.
2. Menu **O Coveiro → 8. Montar a vigília** (adiciona o PlayerInteractor no Player, o CheckpointManager, o HUD e 2 altares: "Altar do Portão", que é o inicial, e "Altar da Cripta", do outro lado do mapa).
3. **Window → AI → Navigation**: nada a fazer, o NavMesh é refeito ao dar Play (os altares viram obstáculos sozinhos).

## Como testar
- Solo: K algumas vezes até cair → desperta no Altar do Portão. Ande até o Altar da Cripta, aperte E → "VIGÍLIA RENOVADA". Pare o Play, dê Play de novo → nasce na Cripta.
- Co-op (Multiplayer Play Mode): um cai (K), o outro vai até ele e segura E.
- O save fica em `Application.persistentDataPath/vigilia.json` (o caminho aparece no Console ao salvar).

## Arquitetura (para explicar)
- `IInteractable` + `Interactables` (Core/Interaction.cs): tudo que é interagível se registra; o `PlayerInteractor` escolhe o mais próximo. Altar e jogador caído são só duas implementações — túmulos do rito e portas entram do mesmo jeito.
- Autoridade: o DONO escolhe e segura (resposta imediata); o HOST confere distância/estado e aplica (anti-trapaça).
- `CheckpointManager` (World): altar ativo (NetworkVariable), descanso, "todos caídos", save. Único objeto de rede novo na cena.
- `SaveSystem` (Core): JsonUtility, grava num .tmp e troca (um crash no meio não corrompe o save).
- HUD só lê o estado e escuta `GameEvents.OnNotice` (Observer).
