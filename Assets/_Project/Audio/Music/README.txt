# Trilhas Musicais (BGM) — O Tribunal das Almas (Setor de Triagem 7)

Coloque nesta pasta (Assets/_Project/Audio/Music/) os arquivos de música nos formatos `.mp3`, `.wav` ou `.ogg` com os nomes abaixo:

- `bgm_menu` — Música do Menu Principal e Cartão de Abertura do Ato I.
- `bgm_desk_loop` — Música ambiente em loop discreto durante os 3 dias de expediente na bancada e no Balancete.
- `bgm_ending_freedom` — Música do Final 1 ("O Salto Livre").
- `bgm_ending_dark` — Música dos Finais 2 ("Sócio do Abismo"), 3 ("A Engrenagem Perfeita") e tela de Game Over.

Após adicionar ou substituir os arquivos de áudio aqui, execute na Unity o menu:
`Tools/Demo Ato 1/5. Aplicar Ajustes Bloco 5A e Conectar Musicas`

O sistema conectará automaticamente todas as faixas encontradas ao `_AudioManager` da cena `Demo_Act1.unity`.
Qualquer faixa não fornecida permanecerá silenciosa em runtime sem gerar erros no Console.
