# Low Poly Air Combat — FlightLab

Protótipo de voo livre para Windows. Escolha **Ilha da Bruma** (costa e colinas)
ou **Serra Âmbar** (vale e cristas rochosas) no menu. Você começa na pista com o
F-15E e pode taxiar, decolar e pousar. Os dois cenários são originais e funcionam
offline. Ainda não há cockpit, combate ou campanha.

## Jogar a build local

Abra `Builds/FlightLab/FlightLab.exe` se a build já estiver presente. Mantenha
todos os arquivos da pasta juntos. **Não é necessário abrir o Unity, a Steam
ou o Tiny Combat Arena para rodar a build.**

## Rodar no Unity

1. No Unity Hub, vá a **Projects → Add → Add project from disk** e selecione a
   raiz deste repositório. Use o editor **6000.7.1f1**.
2. Após a importação, escolha **FlightLab → Abrir cena** no menu do Editor.
   A primeira abertura prepara o menu, as duas cenas e uma cópia local do modelo.
3. Pressione **Play** no Unity e escolha um mapa no menu. Se estiver com cenas
   geradas por uma versão anterior, use **FlightLab → Regerar cenas** primeiro.

Se o editor não encontrar o modelo, indique o arquivo sem extensão
`assetsGlobal Skies Collection`, que normalmente está em
`C:/Program Files (x86)/Steam/steamapps/workshop/content/1347550/3443641237/`.
O pacote vem do mod [Global Skies Collection][gsc], de Viperu Zeiro e
colaboradores. O projeto não altera o download da Oficina nem depende do jogo
original depois de gerar a cópia local. O modelo importado e a cena gerada não
fazem parte do Git. Não é necessário instalar Blender.

## Controles

| Ação | Teclado | Controle Xbox |
|---|---|---|
| Aumentar / reduzir potência | Shift / Ctrl | Direcional ↑ / ↓ |
| Erguer / baixar o nariz | S / W | Analógico esquerdo ↑ / ↓ |
| Inclinar para esquerda / direita | A / D | Analógico esquerdo ← / → |
| Direção no solo / guinada no ar | Q / E | Gatilho esquerdo / direito |
| Trem de pouso | G | Y |
| Frear no chão | B | A |
| Orbitar a câmera | Botão direito do mouse + arrastar | Analógico direito |
| Zoom da câmera | Rodinha do mouse | — |
| Recentrar a câmera | C | Clique no analógico direito |
| Abrir / fechar a carta | M | X |
| Reiniciar na pista | R | View |
| Pausar | Esc | Menu |

O mouse em órbita só move a câmera. A carta pausa o voo e mostra sua posição,
rumo e pista. Para trocar de cenário, use **Esc → Menu principal**.

**Teste rápido:** segure **Shift** até a potência subir. Após ganhar velocidade,
segure **S** brevemente para tirar o nariz da pista e solte para estabilizar.
Use **A/D** para inclinar e virar, nivelando as asas ao alinhar para pousar.
Confirme **Trem baixado**, reduza a potência com **Ctrl** e faça uma descida
suave. Deixe o avião tocar antes de pressionar **B**. Se aparecer aviso de
estol, abaixe o nariz e aumente a potência.

Com a potência alta, as plumas dos motores aparecem; motor, vento, rolagem e
toque na pista têm efeitos sonoros originais. Não há música.

Para gerar outra build, prepare as cenas no menu FlightLab e use
**File → Build Profiles → Windows → Build**.
Se escolher o mesmo destino da build local, feche o jogo antes.

O [Mini Flight Simulator][mini] serviu como referência para o terreno procedural
e a atmosfera, e o [MouseFlight][mouse] para separar câmera e pilotagem.
Esses projetos não são dependências da build.

[gsc]: https://steamcommunity.com/sharedfiles/filedetails/?id=3443641237
[mini]: https://github.com/yamcocoadreamer/MiniFlightSimulator
[mouse]: https://github.com/brihernandez/MouseFlight
