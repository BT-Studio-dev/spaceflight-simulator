# Astronautas 1.1.0 — astronauts for Spaceflight Simulator 1.6

Spaceflight Simulator 1.6 already ships with astronauts (crew in capsules, EVA, walking,
jetpack, flags) but keeps them switched off. This mod switches them on and fixes the bugs
that show up once they are on. It uses the game's parts, models, animations and mission log.

*Português abaixo.*

## Install

1. Copy the `Astronautas` folder (with `Astronautas.dll` inside) into
   `Spaceflight Simulator Game/Mods/`.
2. Start the game. The mod appears in the mods menu as **Astronautas**.

Minimum game version 1.6.00. Tested on the 1.6.00.16 PC build (b552).

## How to play

- **Crew**: in the build screen, click a capsule and press **Assign**. Pick an astronaut
  or press **Create** to make a new one. Press **Cancel** to leave the list.
- **Edit astronaut**: open this from **Assign**. Choose an available astronaut or one seated
  in the current build. Use **Rename** to replace the name with letters, digits and spaces.
  The seat in the current build follows the new name. A rocket design saved before the
  rename opens with that seat empty because the old name no longer exists in the world.
- Use **Appearance** to cycle the **Suit**, **Visor** and **Backpack** through ten colors, including
  **Black** and **White** after **Graphite**. **Original** uses the colors of the game. The preview
  shows the contrasting outline and the light trim on dark suits. Each change saves immediately
  with the world and follows the astronaut when renamed. **Cancel** closes the menu.
- **Dismiss**: confirm to remove the selected astronaut and their colors from the world.
  Release their seat or recover them from the mission first.
- **Capsules need crew**: a capsule without an astronaut cannot steer the rocket. This is
  how the game is designed; the launch warning says so. Probes still work without crew.
- **Exit**: in flight, click the capsule and press **Exit**. On a settled rocket, including
  on the Moon, the mod looks for a clear spot beside the hatch to place the astronaut on the ground.
  Press **Close** to leave the capsule menu.
- **Walk and jump**: A/D to walk, W for a full jump (the game's "Move using RCS" keys).
  As gravity drops the walk turns into a slow-motion run: each step is a real hop onto the other
  boot (the body leaves the ground), with speed, cadence and flight time following gravity
  (Earth walks normally). The jetpack stays off during these step hops.
  After a tumble, the standing pose rotates upright with the game’s own body rotation.
- **Jetpack**: after 0.6 s in the air, W/A/S/D fire the jetpack. On Earth a jump is
  too short for that; it is meant for space and low gravity (Moon).
- **Water**: float and swim with A/D on the surface. In the shallows, walk on the bottom.
- **Board**: as the astronaut, click the capsule (from up to 20 m) and press **Board**.
- **Flag**: while on the ground in EVA, press **G** or **Plant flag**, then choose a design.
  The last design you planted is at the top. **Default** uses the game's flag.
  **All countries** lists flags for every country, including ISO territories and Kosovo,
  by region.
  The game checks the ground and the distance from other flags when you choose.
  Flags: [flag-icons by Panayiotis Lipiridis (MIT)](https://github.com/lipis/flag-icons).
- **Rock sample**: click a small rock while on EVA and select **Collect rock** from less than
  6 m away. The sample is recorded in the mission log, including after boarding.
- **Astronaut name**: on EVA the astronaut's name shows above them (not over the capsule).
  It is on by default. Press **N** to toggle it. The mod remembers this setting
  between sessions, and both **G** and **N** can be changed in the game's key settings.
- **Recover**: when the game allows recovery, choose **Recover** for a crewed rocket or an
  astronaut on EVA. The crew returns alive and the game records the usual log and rewards.
  When a crewed rocket is ineligible for recovery, the game warns that destruction kills the crew.

## Custom flags

- **Image**: put a PNG, JPG or JPEG file in `Mods/Astronautas/Flags/`. Open **Choose flag**
  in EVA and select the name shown without the file extension. The image is centered,
  keeps its proportions and uses black for empty or transparent areas.
- **Channel**: copy the included `Flags/Example Channel/` folder under a new name.
  Put your avatar in it and edit `canal.txt` in UTF-8. The avatar must be in the same
  folder as the text file. The mod crops it to a circle and draws up to two lines in
  Roboto (Medium for the name, Regular for the subtitle). Both fonts are included under
  the SIL Open Font License 1.1 in `OFL.txt`. The circle has a thin ring in the text
  color by default. Add `ring=no` to hide it. Use hex colors starting with `#`.
  The subtitle is optional.

- **Channel options**: `badge=orbital-badge.png` places a badge to the right of the name.
  The pair stays centered and scales down to fit. Use `font=your-font.ttf` to load a font
  from the channel folder for both lines. If it cannot be loaded, the flag uses the game's font.
  The name starts with `@` automatically unless it already starts with one.
  Use `at=no` to disable the automatic prefix.

```ini
image=avatar.png
name=Orbital Club
subtitle=Mission Member
background=#111C2F
text=#FFFFFF
badge=orbital-badge.png
```

The world stores each flag design by location. Keep your custom images and channel folders
with the mod when moving to another PC. A missing image displays the game's flag until
the image is available again and the world is reloaded.

## What this mod fixes in the game's unfinished astronaut code

- The build screen has no astronaut menu: **Assign** crashed. The mod adds a simple list
  (pick or create).
- The build screen did not know the world's astronauts: astronauts created there vanished at
  launch ("Astronaut X is not available"), and a rocket design that already had crew crashed
  while loading. The build screen now uses the world's roster and saves changes back.
- Clicking a capsule in flight (and boarding from EVA) crashed, because the flight scene
  lacks the part menu the game uses. The mod shows the same buttons in a list.
- Clicking empty space in flight would throw an error every time; that call is left as it was.
- Ground exit now checks for support and clearance beside the capsule in low gravity, too.
- The flag button uses the game's plant action and looks for the ground from the astronaut's height.
- The jetpack honors infinite fuel with an empty tank and keeps the physics log quiet.
- Astronauts assigned to the current build, seated in a rocket or on EVA cannot be discharged.

## Not included

Things the game itself never finished are left out: the "Crew_New" part stays disabled,
there are no astronaut skills, missions or new art.

## Removing the mod

Back up the world before deleting the `Astronautas` folder. The base game disables EVA,
flags and astronaut save data, and capsules can control the rocket without crew again.

---

# Astronautas 1.1.0 — astronautas no Spaceflight Simulator 1.6

O Spaceflight Simulator 1.6 já traz os astronautas (tripulação nas cápsulas, EVA, andar,
mochila a jato, bandeiras), mas desligados. Este mod liga e corrige os erros que aparecem
quando eles estão ligados. Usa as peças, os modelos, as animações e o diário do jogo.

## Instalar

1. Copie a pasta `Astronautas` (com o `Astronautas.dll` dentro) para
   `Spaceflight Simulator Game/Mods/`.
2. Abra o jogo. O mod aparece no menu de mods como **Astronautas**.

Versão mínima do jogo 1.6.00. Testado na 1.6.00.16 (PC, b552).

## Como jogar

- **Tripulação**: na construção, clique numa cápsula e aperte **Assign**. Escolha um
  astronauta ou aperte **Create** para criar um. Use **Cancelar** para sair da lista.
- **Editar astronauta**: abra a opção em **Assign** e escolha quem está livre ou sentado
  na construção atual. Use **Renomear** para trocar o nome, com letras, números e espaços.
  A vaga na construção acompanha a mudança. Uma planta salva antes da troca abre com
  a vaga vazia porque o nome antigo deixou de existir no mundo.
- No menu **Aparência**, clique em **Traje**, **Visor** ou **Mochila** para alternar entre dez cores,
  incluindo **Preto** e **Branco** depois de **Grafite**. **Original** usa as cores do jogo. A prévia
  mostra o contorno contrastante e os detalhes claros dos trajes escuros. Cada clique salva a
  aparência no mundo. Ela acompanha o astronauta após renomear. **Cancelar** fecha o menu.
- **Dispensar**: confirme para tirar do mundo o astronauta escolhido e suas cores.
  Libere a vaga ou recupere o astronauta da missão primeiro.
- **Cápsula precisa de tripulante**: sem astronauta, a cápsula não controla o foguete. É assim
  que o jogo foi feito; o aviso do lançamento diz isso. Sondas continuam funcionando sem ninguém.
- **Sair**: em voo, clique na cápsula e aperte **Sair**. Com o foguete assentado, inclusive
  na Lua, o mod procura apoio e espaço livre no chão ao lado da escotilha. Use **Fechar**
  para sair do menu da cápsula.
- **Andar e pular**: A/D para andar, W para dar um pulo grande (as teclas "Move using RCS"
  do jogo). Conforme a gravidade cai, a caminhada vira uma corrida em câmera lenta: cada
  passo é um pulo de verdade (o corpo sai do chão) que pousa na outra bota, com velocidade,
  ritmo e tempo no ar pela gravidade (na Terra, caminhada normal). A mochila não acende
  nesses pulos de passo. Depois de uma queda, a pose em pé acompanha o giro do corpo do jogo.
- **Mochila a jato**: depois de 0,6 s no ar, W/A/S/D acendem a mochila. Na Terra o pulo é
  curto demais; ela é para o espaço e gravidade baixa (Lua).
- **Água**: boie e nade com A/D na superfície. No raso, ande pelo fundo.
- **Embarcar**: como astronauta, clique na cápsula (até 20 m) e aperte **Board**.
- **Bandeira**: no chão em EVA, aperte **G** ou **Fincar bandeira** e escolha um desenho.
  A última opção fincada fica no topo. **Padrão** usa a bandeira do jogo.
  **Todos os países** lista as bandeiras de todos os países, incluindo os territórios ISO
  e Kosovo, por região. O jogo verifica o chão e a distância de outras bandeiras quando você escolhe.
  Flags: [flag-icons by Panayiotis Lipiridis (MIT)](https://github.com/lipis/flag-icons).
- **Amostra de pedra**: em EVA, clique numa pedra pequena e aperte **Coletar pedra** a menos
  de 6 m. A coleta entra no diário da missão e continua nele depois do embarque.
- **Nome do astronauta**: fora da cápsula, o nome aparece acima do astronauta (não sobre a
  cápsula). Vem ligado por padrão. Aperte **N** para alternar. O mod guarda
  essa escolha entre sessões e dá para mudar **G** e **N** na lista de teclas do jogo.
- **Recuperar**: quando o jogo permite a recuperação, escolha **Recuperar** para o foguete
  tripulado ou o astronauta em EVA. O tripulante volta vivo, com o diário e as recompensas
  normais. Se a nave tripulada não puder ser recuperada, o jogo avisa que destruí-la mata
  quem está a bordo.

## Bandeiras personalizadas

- **Imagem**: coloque um arquivo PNG, JPG ou JPEG em `Mods/Astronautas/Flags/`. Em EVA,
  abra **Escolher bandeira** e selecione o nome exibido sem a extensão do arquivo. A
  imagem fica centralizada e mantém as proporções, com preto nas áreas vazias ou transparentes.
- **Canal**: copie a pasta de exemplo `Flags/Example Channel/` com outro nome. Coloque
  nela o seu avatar e edite o `canal.txt` em UTF-8. O avatar precisa ficar na mesma pasta
  que o texto. O mod recorta a imagem em círculo e desenha até duas linhas em Roboto
  (Medium no nome, Regular na segunda linha). As fontes acompanham o mod sob a licença
  SIL Open Font License 1.1, em `OFL.txt`. Por padrão, o círculo tem um aro fino na cor
  do texto. Adicione `ring=no` para ocultá-lo. As cores são hexadecimais e começam com
  `#`. A segunda linha é opcional.

- **Opções de canal**: `badge=orbital-badge.png` põe o selo à direita do nome.
  O conjunto fica centralizado e diminui para caber. Use `font=sua-fonte.ttf` para
  carregar uma fonte da pasta do canal nas duas linhas. Se ela falhar, a bandeira usa a fonte do jogo.
  O mod acrescenta `@` quando o nome começa sem ele.
  Use `at=no` para desativar esse prefixo automático.

```ini
imagem=avatar.png
nome=Clube Orbital
linha2=Astronauta Nível 3
fundo=#111C2F
texto=#FFFFFF
badge=orbital-badge.png
```

O mundo guarda o desenho de cada bandeira pelo local. Leve as imagens personalizadas e
as pastas de canal com o mod ao trocar de PC. Se faltar uma imagem, a bandeira do jogo
aparece até a imagem voltar à pasta e o mundo ser recarregado.

## O que o mod corrige no código inacabado dos astronautas

- A construção não tem o menu de astronautas: o **Assign** dava erro. O mod mostra uma lista
  simples (escolher ou criar).
- A construção não conhecia os astronautas do mundo: quem era criado ali sumia no lançamento
  ("Astronaut X is not available") e uma planta que já tinha tripulante quebrava ao abrir.
  Agora a construção usa a lista do mundo e grava de volta o que mudar.
- Clicar na cápsula em voo (e embarcar em EVA) dava erro, porque a cena do voo não tem o menu
  de peça que o jogo usa. O mod mostra os mesmos botões numa lista.
- Clicar no vazio em voo daria erro a cada clique; essa chamada fica como estava.
- A saída no chão procura apoio e espaço livre ao lado da cápsula também em gravidade baixa.
- O botão da bandeira usa a ação do jogo e busca o chão a partir da altura do astronauta.
- A mochila respeita o combustível infinito com tanque vazio e deixa de escrever no log a cada passo.
- O mod bloqueia a dispensa de astronautas atribuídos à construção atual, a bordo ou em EVA.

## Fora do mod

O que o próprio jogo não terminou fica de fora: a peça "Crew_New" continua desligada e não há
habilidades, missões nem arte nova para os astronautas.

## Tirar o mod

Faça uma cópia do mundo antes de apagar a pasta `Astronautas`. O jogo base desativa EVA,
bandeiras e a gravação do estado dos astronautas. As cápsulas voltam a controlar sem tripulante.
