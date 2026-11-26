# Guia da Semana 4 — Jogar pela internet + menu principal

## O que mudou
- **Partida online com código**: o host clica em *Hospedar partida online*, recebe um código curto (ex.: `K7F2QX`) e passa para o parceiro, que digita o código e clica *Entrar*. Funciona entre casas diferentes, sem abrir porta no roteador.
- **Como funciona por baixo**: o pacote *Multiplayer Services* da Unity cria uma "sessão" com **Relay** — um servidor da Unity que só repassa os pacotes entre os dois jogadores. O login é anônimo (sem conta). O jogo continua sendo host-cliente com Netcode for GameObjects; só muda o "caminho" dos pacotes.
- **Menu principal de verdade (uGUI)**: Jogar sozinho · Hospedar online · Entrar com código · Rede local por IP (plano B, se a internet falhar na apresentação) · Sair.
- **Pausa (Esc / Start no controle)**: mostra o código da sala, copiar código, continuar, sair da partida. O jogo não congela (é online), só o seu personagem para de obedecer.
- Se a conexão cair, o jogo volta ao menu mostrando o motivo.
- O menu antigo de teste (OnGUI) some sozinho quando o novo existe.

## Passo a passo na Unity
1. Abra o projeto e espere a Unity baixar o pacote **Multiplayer Services 2.3.3** (barra de progresso no canto inferior direito).
2. Menu **O Coveiro → 7. Adicionar menu principal (Semana 4)**.
3. Confira em **Edit → Project Settings → Services** que o projeto está ligado ao Unity Cloud (já está).
4. Se ao hospedar aparecer erro de serviço/Relay: entre em **cloud.unity.com → seu projeto → Multiplayer → Relay** e ative (plano gratuito basta).

## Como testar
- **Num computador só**: Window → Multiplayer → Multiplayer Play Mode, ative um Player 2. Play → janela 1: *Hospedar partida online* → copie o código (aparece no topo) → janela 2: cole o código → *Entrar*.
- **Com o colega**: gere a build (Mac/Windows/Linux), um hospeda e manda o código pelo WhatsApp.

## Arquivos
- `Scripts/Network/ConnectionManager.cs` — solo, LAN, online (Relay), sair, limite de 2 jogadores.
- `Scripts/UI/MainMenu.cs` — menu, aviso do código, pausa (interface montada por código).
- `Scripts/Player/PlayerInputReader.cs` — `InputBlocked` (personagem ignora o controle com menu aberto).
- `Scripts/Editor/OnlineSetup.cs` — item 7 do menu O Coveiro.
