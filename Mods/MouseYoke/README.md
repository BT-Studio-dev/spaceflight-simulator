# Mouse Yoke 1.0.0

Fly a rocket with the mouse in the PC version of Spaceflight Simulator. Cursor height controls throttle and horizontal distance from the center controls rotation.

*Português abaixo.*

## Install

1. Extract the release ZIP and copy its mod folder (containing `MouseYoke.dll`) to `Spaceflight Simulator Game/Mods/`.
2. Start or restart the game. Look for the mod in the mods menu and its toggle in the key settings.

The minimum game version is 1.6.00. The mod builds against the locally installed PC version. SFS 1.6 and the 1.7 beta expose the same game members used here. The mod, including mouse RCS, was tested in the PC version 1.6.00.16 on Windows. Other PC systems use Unity mouse input without cursor repositioning.

## Fly with the mouse

- Press **F** in flight to turn the yoke on or off. You can rebind it in the game's key settings.
- Move up for throttle. With the defaults, the center and the whole lower half give 0%. Move left or right to turn. The center has a dead zone where the game brakes rotation.
- The middle mouse button toggles the engine. Scrolling still zooms. Mouse control continues over the in-flight buttons.
- The turn keys (**Q/E** by default) take over while held. Keyboard throttle changes stay in effect until the mouse requests a different percentage.
- The yoke pauses in the map, in menus, when the game loses focus, without rocket control, during non-physics time warp and outside physics range. It stays active at 3× with physics. On Windows, engaging or resuming the yoke places the cursor at the current throttle in the horizontal center.
- With the rocket's RCS on, the mouse translates up, down and sideways in screen coordinates by pulsing the thrusters. Throttle stays where it was. The cursor starts at the center, and the movement keys take over while held.

## Configuration

Edit `config.txt` in the installed mod folder. The mod creates it with comments on first load. Turn the yoke off and back on to apply changes. Missing or invalid values fall back to their defaults and produce a `[MouseYoke]` warning in Player.log.

| Key | Default | Meaning |
| --- | --- | --- |
| `dead_frac` | `0.02` | Half-width of the dead zone as a fraction of screen height. Keep it below half of `full_frac`. |
| `full_frac` | `0.90` | Fraction from center to edge for full turn or RCS. Greater than 0 and at most 1. |
| `expo` | `0.65` | Cubic share of the curve. 0 is linear and 1 is fully cubic. |
| `zero_frac` | `0.52` | Height from the bottom up to which throttle is 0%. At least 0.5. |
| `top_frac` | `0.90` | Height from the bottom at which throttle reaches 100%. Above `zero_frac` and at most 1. |
| `mouse_rcs` | `true` | Use mouse translation when the rocket's RCS is on. |
| `middle_button_engine` | `true` | Toggle the engine with the middle mouse button. |
| `overlay` | `game` | Use `game`, `hidden-from-capture` or `off`. |

The default `game` overlay follows the cursor in the flight view and appears in recordings. On Windows, `hidden-from-capture` uses a separate click-through window with `WDA_EXCLUDEFROMCAPTURE`. If Windows rejects the setting or cannot confirm it, the overlay stays hidden. Use `off` to hide the cursor overlay.

## For mod authors

The public API lives in `MouseYoke.MouseYokeApi` in `MouseYoke.dll`. Call it from the game thread.

- `bool IsActive` reports whether the yoke is engaged, including while paused.
- `void Toggle()` uses the same path as the player's key. It does nothing outside the world scene.
- `void Deactivate(string reason)` releases the controls if active. Pass a short English reason for Player.log, or `null` for a quiet stop.
- `event Action Activated` fires after a successful activation.
- `event Func<bool> ActivationBlocked` accepts guards. Any guard returning `true` vetoes activation.

Use `+=` and `-=` to subscribe and unsubscribe both events. Remove your handlers when your logic stops, including before a hot reload. To integrate optionally, look for the API type among loaded assemblies and bind its public static members by reflection.

---

# Manche pelo mouse 1.0.0

Pilote um foguete com o mouse na versão de PC do Spaceflight Simulator. A altura do cursor controla a potência e a distância horizontal do centro controla o giro.

## Instalar

1. Extraia o ZIP da versão e copie a pasta do mod (com `MouseYoke.dll` dentro) para `Spaceflight Simulator Game/Mods/`.
2. Abra ou reinicie o jogo. O mod aparece no menu de mods e o atalho fica nas configurações de teclas.

A versão mínima do jogo é 1.6.00. O mod foi compilado contra a versão de PC instalada. A 1.6 e a beta 1.7 têm os mesmos membros do jogo usados aqui. O mod, incluindo o RCS pelo mouse, foi testado na versão 1.6.00.16 de PC, no Windows. Em outros sistemas de PC, o mod lê o cursor pelo Unity e pula o reposicionamento.

## Como pilotar

- Aperte **F** em voo para ligar ou desligar o manche. Dá para trocar a tecla nas configurações do jogo.
- Suba o cursor para acelerar. Com os padrões, o centro e a metade de baixo dão 0%. Mova para a esquerda ou para a direita para girar. O centro tem uma zona morta onde o jogo freia o giro.
- O botão do meio liga ou desliga o motor. A rodinha continua dando zoom. O manche vale com o cursor sobre os botões em voo.
- As teclas de giro (**Q/E** por padrão) mandam enquanto estão apertadas. A potência ajustada pelo teclado vale até o mouse pedir outra porcentagem.
- O manche pausa no mapa, em menus, sem foco, sem controle do foguete, longe da física e com o tempo acelerado sem física. A 3×, que ainda tem física, ele continua funcionando. No Windows, ao ligar ou retomar, o cursor vai para o centro horizontal na altura da potência atual.
- Com o RCS do foguete ligado, o mouse move o foguete para os lados, para cima e para baixo na tela, pulsando os propulsores. A potência fica como está. O cursor começa no centro e as teclas de movimento mandam enquanto estão apertadas.

## Configuração

Edite `config.txt` na pasta do mod instalado. O arquivo nasce com comentários em inglês. Desligue e ligue o manche para aplicar as mudanças. Valores inválidos ou ausentes voltam ao padrão e geram um aviso com o prefixo `[MouseYoke]` no Player.log. Use ponto como separador decimal.

| Chave | Padrão | Efeito |
| --- | --- | --- |
| `dead_frac` | `0.02` | Meia largura da zona morta em fração da altura da tela. Deve ficar abaixo da metade de `full_frac`. |
| `full_frac` | `0.90` | Fração do centro até a borda para giro ou RCS cheio. Maior que 0 e até 1. |
| `expo` | `0.65` | Parcela cúbica da curva. 0 é linear e 1 é totalmente cúbica. |
| `zero_frac` | `0.52` | Altura a partir de baixo até onde a potência é 0%. No mínimo 0.5. |
| `top_frac` | `0.90` | Altura a partir de baixo em que a potência chega a 100%. Acima de `zero_frac` e até 1. |
| `mouse_rcs` | `true` | Mover pelo mouse com o RCS do foguete ligado. |
| `middle_button_engine` | `true` | Alternar o motor com o botão do meio. |
| `overlay` | `game` | Use `game`, `hidden-from-capture` ou `off`. |

O modo `game` segue o cursor na tela de voo e aparece nas gravações. No Windows, `hidden-from-capture` usa uma janela separada que deixa o clique passar e é marcada com `WDA_EXCLUDEFROMCAPTURE`. Se o Windows recusar ou não confirmar a marcação, a caixinha fica escondida. Use `off` para ocultar a caixinha.
