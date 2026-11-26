# Guia da Semana 7 — Cenário mais bonito e som

## Cenário (refazer a Área 1)
- Paredes, cercas e pisos agora são modelos do KayKit encaixados automaticamente (cerca de ferro no cemitério, paredes de pedra e piso de madeira na casa). Os colliders continuam sendo blocos invisíveis.
- Chão com textura gerada (musgo, terra, folhas secas), caminho de pedras, árvores de outono emoldurando o mapa, abóboras e uma lanterna de abóbora no portão.
- Luz: lua azulada com sombras + velas quentes; névoa roxa; **pós-processamento** (bloom, vinheta, sombras azuis e luzes alaranjadas, granulado de filme).
- Partículas: névoa baixa e vaga-lumes no cemitério; poeira dourada na casa.
- **Rode de novo O Coveiro → 9** (recria a cena). Para a cena de teste ganhar a mesma luz: abra-a e rode **O Coveiro → 10**.

## Som
- 26 sons gerados por síntese (sem baixar nada): golpes da pá, acertos em osso/carne, dano, esquiva, frasco, lanterna, grito do Vigia, ossos caindo, grito/teleporte/investida da Viúva, sino do altar, badalada do rito, caído/reanimar, clique de menu.
- Música: **tema de Lia** (caixinha de música, lá menor) no jogo e no menu; **música do chefe** (tambor + drone + cordas) entra suave quando a Viúva acorda. Vento de fundo sempre.
- O "ouvido" fica no seu personagem (não na câmera), então sons à esquerda soam à esquerda.
- Nada de áudio vai pela rede: cada PC toca os sons a partir dos estados que já são sincronizados.
- Arquivos em `Assets/_Project/Resources/Audio`. Para trocar um som, basta substituir o .wav mantendo o nome. `Tools/gerar_sons.py` regera tudo.
