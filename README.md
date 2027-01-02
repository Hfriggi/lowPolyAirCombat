# Low Poly Air Combat — FlightLab

Protótipo de voo livre para Windows. No menu, escolha uma aeronave e voe na
**Ilha da Bruma** (costa e colinas) ou na **Serra Âmbar** (vale e cristas rochosas).
O F-15E é a seleção inicial; o F-16A e o MiG-29 aparecem quando seus dados
locais são preparados. Os dois cenários começam na pista e funcionam offline.
Ainda não há cockpit, combate ou campanha.

## Jogar a build local

Abra `Builds/FlightLab/FlightLab.exe` se a build já estiver presente. Mantenha
todos os arquivos da pasta juntos. **Não é necessário abrir o Unity, a Steam
ou o Tiny Combat Arena para rodar a build.**

### Instalar MapPacks

Copie a pasta inteira de um mapa de `mapGenerator/maps/` para `maps/` na
raiz do repositório. Por exemplo:
`maps/sinai-peninsula-2/20270101.205937.810046/Windows64/map.json`.
Mantenha `credits.json` e `bundles/` na mesma pasta do manifesto. Não importe
os arquivos em `Assets/`: o Editor e a build oficial usam a mesma pasta da
raiz. Numa distribuição fora do repositório, use `maps/` ao lado do executável.

No menu inicial, selecione a aeronave e o mapa. Clique em **Atualizar mapas**
se já estiver no menu quando copiar um pacote. Quando houver mais de um ponto
de partida, use as setas ao lado da pista e clique em **Voar**. Pacotes com
manifestos, versões ou arquivos incompatíveis são indicados na lista; a
integridade dos bundles é verificada ao carregá-los. Se houver várias versões
compatíveis e completas do mesmo mapa, o menu mostra somente a mais recente.
As versões anteriores ficam no disco, e os mapas nativos continuam disponíveis.

Se a versão encontrada tiver um `thumbnail.png` de 256 × 256 ao lado do
`map.json`, o menu mostra a imagem no cartão. Pacotes antigos ou com uma
imagem inválida continuam disponíveis e usam a miniatura genérica.

São aceitos MapPacks v1 de **Windows64, Unity 6000.7.1f1 e URP 17.7.0**,
tanto com Terrain/Lit (inclusive pacotes antigos sem metadados de shader)
quanto com `super-simple-terrain` na revisão `1.0.0` do MapGenerator.
O shader adaptado e seu passe adicional vêm no bundle compartilhado, junto
com os recursos do terreno. O jogo preserva o material, a cor regional e o
instancing exportados. Não é necessário instalar o MapGenerator, importar
shaders ou baixar texturas. Se faltar um shader ou uma dependência, instale
novamente o pacote completo; o jogo informa o erro em vez de trocar o
material do terreno.

**Ilha da Bruma** e **Serra Âmbar** usam a física do JSBSim oficial 1.3.3.
O F-15E usa a malha do Strike Eagle com o modelo de voo de referência **F-15 Eagle
(beta)** do JSBSim ajustado para o jogo, não um modelo validado do Strike Eagle.
O HUD mostra a velocidade calibrada (KCAS). Deixe o motor ganhar potência
durante a corrida de decolagem e use toques suaves no nariz. A faixa final
do acelerador aciona a pós-combustão no modelo de voo; o HUD indica **PC**
quando ela está ativa.

No F-15, a assistência de curva entra gradualmente acima de 200 KCAS, com
pós-combustão e asas inclinadas. Ao segurar **S**, ela suaviza a puxada excessiva
sem cancelar o comando, para ajudar a conservar energia; não trava a velocidade nem atua em baixa
velocidade ou em manobra vertical. Incline o avião com **A/D** para iniciar
a curva.
O F-16A usa a definição F-16A do JSBSim como base, com visual do FlightGear.
O MiG-29 tem visual do FlightGear e dinâmica simcade independente em JSBSim;
não usa os coeficientes do F-15 nem executa YASim. Em voo rápido com as asas
próximas da horizontal, ao soltar **S/W** o MiG-29 tende a manter a trajetória
comandada em vez de voltar automaticamente ao voo nivelado. O piloto continua
no controle com **S/W**. Nenhum dos novos perfis
está homologado contra tabelas de desempenho reais.
Não é necessário instalar Python ou um compilador para jogar.

## Rodar no Unity

1. No Unity Hub, vá a **Projects → Add → Add project from disk** e selecione a
   raiz deste repositório. Use o editor **6000.7.1f1**.
2. Após a importação, escolha **FlightLab → Abrir cena** no menu do Editor.
   A primeira abertura prepara o menu, as duas cenas e uma cópia local do modelo.
3. Pressione **Play** no Unity e escolha uma aeronave e um mapa. Se estiver com cenas
   geradas por uma versão anterior, use **FlightLab → Regerar cenas** primeiro.

Se o editor não encontrar o modelo, indique o arquivo sem extensão
`assetsGlobal Skies Collection`, que normalmente está em
`C:/Program Files (x86)/Steam/steamapps/workshop/content/1347550/3443641237/`.
O pacote vem do mod [Global Skies Collection][gsc], de Viperu Zeiro e
colaboradores. O projeto não altera o download da Oficina nem depende do jogo
original depois de gerar a cópia local. O modelo importado e a cena gerada não
fazem parte do Git. Não é necessário instalar Blender.

### Preparar F-16A e MiG-29 localmente

Com os ZIPs `f16.zip` e `Mig-29.zip` fornecidos pelo usuário em `docs/avioes`,
e a fonte do JSBSim 1.3.3 já disponível:

```powershell
python -m pip install Pillow
python -B Native/JSBSim/stage_flightgear.py docs/jsbsim-source docs/avioes
```

Use o caminho real da fonte do JSBSim no primeiro argumento do script.
Depois escolha **FlightLab → Regerar cenas**. A conversão AC3D e as texturas
ficam locais, junto aos avisos de licença originais dos dois pacotes.
Confira as condições de redistribuição antes de publicar esses visuais.

## Controles

| Ação | Teclado | Controle Xbox |
|---|---|---|
| Aumentar / reduzir potência | Shift / Ctrl | Direcional ↑ / ↓ |
| Erguer / baixar o nariz | S / W | Analógico esquerdo ↑ / ↓ |
| Inclinar para esquerda / direita | A / D | Analógico esquerdo ← / → |
| Direção no solo / guinada no ar | Q / E | Gatilho esquerdo / direito |
| Trem de pouso | G | Y |
| Frear no chão | B | A |
| Usar freio aerodinâmico em voo | Segurar V | Segurar LB |
| Orbitar a câmera | Botão direito do mouse + arrastar | Analógico direito |
| Zoom da câmera | Rodinha do mouse | — |
| Recentrar a câmera | C | Clique no analógico direito |
| Abrir / fechar a carta | M | X |
| Reiniciar na pista | R | View |
| Pausar | Esc | Menu |

O mouse em órbita só move a câmera. A carta pausa o voo e mostra sua posição,
rumo e pista. Para trocar de cenário, use **Esc → Menu principal**.

## Atmosfera dos mapas

**Ilha da Bruma** e **Serra Âmbar** já iniciam com céu físico, névoa e nuvens
volumétricas. **F7** alterna entre **céu
original**, **céu físico** e **céu físico + nuvens** em qualquer mapa. As
sombras das nuvens ficam desligadas. Não há mais uma cena de laboratório
separada no menu.

Os dois mapas agora têm 25 blocos visuais com três níveis de detalhe. Isso
não troca a malha de colisão, o traçado da pista, a carta nem a física de voo.

Na RTX 3060 Ti, um teste de renderização a 1920 × 1080 com a mesma câmera
registrou medianas de GPU de **0,42 ms** (céu original), **0,52 ms** (céu
físico) e **1,20 ms** (céu físico + nuvens). Foram 90 quadros por modo,
medidos por timestamps D3D11, com nuvens a meia resolução e sem sombras.
Esses números medem o trabalho gráfico nessa vista, não o FPS do jogo inteiro.

O jogo usa os ports MIT [Physically Based Sky URP][pbs] e
[Volumetric Clouds URP][clouds]. São incluídos apenas os módulos de renderização
e as texturas de ruído das nuvens, sem as cenas de exemplo. Os passes legados
ficam excluídos no Unity 6.4+, e o parâmetro de distância da névoa do céu
foi renomeado para não conflitar com o do URP 17.7.

**Teste rápido:** segure **Shift** até a potência subir. Após ganhar velocidade,
segure **S** brevemente para tirar o nariz da pista e solte para estabilizar.
Use **A/D** para inclinar e virar, nivelando as asas ao alinhar para pousar.
Confirme **Trem baixado**, reduza a potência com **Ctrl** e faça uma descida
suave. Deixe o avião tocar antes de pressionar **B**. Se aparecer aviso de
estol, abaixe o nariz e aumente a potência.

Com a pós-combustão ativa, as plumas dos motores aparecem; motor, vento, rolagem e
toque na pista têm efeitos sonoros originais. Não há música.

Para atualizar a build, feche o jogo e use **FlightLab → Gerar build Windows**
no Editor. O comando atualiza sempre `Builds/FlightLab/FlightLab.exe`, sem
criar uma pasta por versão. Builds de diagnóstico ficam fora de `Builds/`.

### Gerar uma release

Com o Unity e as aeronaves preparados, feche o jogo e o Editor. Na raiz do
repositório, passe o nome da versão ao script:

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\New-FlightLabRelease.ps1 -Version v0.1.0-alpha.1
```

O script gera a build oficial e cria um ZIP jogável em `docs/releases/`, com
os MapPacks Windows64 instalados em `maps/` ao lado do executável. As versões
já instaladas são preservadas no ZIP; o jogo mostra a mais recente de cada
mapa. Para jogar, basta extrair tudo e abrir `FlightLab.exe`.

Por padrão, o script anexa o ZIP a um **rascunho de pré-release** em
**Hfriggi/lowPolyAirCombat**. Esse modo exige a conta **Hfriggi** no GitHub CLI
(`gh auth login --hostname github.com`) e o código da build commitado e enviado
ao `origin` oficial. O script verifica a conta pela API do GitHub, não pelo
nome do autor dos commits, e não armazena credenciais.

Use `-Publish` para publicar a pré-release diretamente, ou `-LocalOnly`
para só gerar o ZIP sem acessar o GitHub. Quem apenas clona o repositório
não ganha permissão para publicar nele; mantenha o acesso de escrita do
repositório oficial limitado às contas que podem publicar. Se o Unity estiver
fora da instalação padrão do Hub, passe `-UnityPath`.

## Preparar o JSBSim em um clone novo

O plugin Windows x64 e os arquivos locais de avaliação não entram no Git. Sem
eles, o jogo informa no HUD que está usando a física de reserva do FlightLab.
Para gerar a DLL, use CMake, Ninja e um compilador C/C++ x64
em um terminal com o ambiente do compilador configurado:

```powershell
git clone --depth 1 --branch v1.3.3 https://github.com/JSBSim-Team/jsbsim.git docs/jsbsim-source
cmake -S Native/JSBSim -B docs/jsbsim-build -G Ninja -DCMAKE_BUILD_TYPE=Release -DJSBSIM_SOURCE="$PWD/docs/jsbsim-source"
cmake --build docs/jsbsim-build --target FlightLabJSBSim
python Native/JSBSim/install_local.py docs/jsbsim-source docs/jsbsim-build
```

O instalador gera um perfil aerodinâmico local do FlightLab sem alterar o
XML original. Cada aeronave referencia seu próprio `FlightProfile`, que
seleciona o modelo JSBSim, a faixa de potência e a disponibilidade do freio.

No Unity, use **FlightLab → Regerar cenas** e então **Play**. O modelo fornecido
pelo JSBSim é destinado à avaliação local: o aviso no XML não autoriza a venda
do modelo. Revise separadamente os termos do modelo e da biblioteca LGPL antes
de distribuir uma build com essa opção.

O [Mini Flight Simulator][mini] serviu como referência para o terreno procedural
e a atmosfera, e o [MouseFlight][mouse] para separar câmera e pilotagem.
Esses projetos não são dependências da build.

[gsc]: https://steamcommunity.com/sharedfiles/filedetails/?id=3443641237
[mini]: https://github.com/yamcocoadreamer/MiniFlightSimulator
[mouse]: https://github.com/brihernandez/MouseFlight
[pbs]: https://github.com/jiaozi158/UnityPhysicallyBasedSkyURP/tree/f8f1f3fbc4708f378252b6188ce416a57ccd06af
[clouds]: https://github.com/jiaozi158/UnityVolumetricCloudsURP/tree/26c59bd371cc2af7b70741f6aea01adfdc8cc7bc
