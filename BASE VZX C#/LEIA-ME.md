# BASE VZX C# — C# / Windows Forms

Abra **BASE VZX C#.sln** no Visual Studio 2022 atualizado (17.11 ou superior, recomendado na ultima atualizacao), com SDK .NET 8 e desenvolvimento Windows Forms. O formulário é editável pelo Designer (`VZXESP/MainForm.Designer.cs`).

## Uso

1. Abra o Free Fire **1.132.1 V8A/ARM64** no BlueStacks e entre em uma partida/treinamento.
2. Abra o aplicativo e clique em **Conectar ao BlueStacks**.
3. Use **ESP Box**, **ESP Linha**, **ESP Name**, **ESP Health** e **ESP Skeleton** para controlar os desenhos. Name usa o apelido real quando disponível; sem nome, mostra BOT ou Jogador. Health exibe barra e vida atual/máxima.
4. O **Aimbot Legit** começa desativado. Ao desmarcar ou desconectar, o controlador tenta restaurar as referências que alterou, conferindo contexto, classe e identidade.

O Legit é o mesmo comportamento de troca de nós extraído do Compact: referência de `Player+0x708` para `Player+0x6A8`. Ele não move a câmera nem é um sistema de mira suave. O efeito sobre o acerto de tiros não foi confirmado.

## Estrutura

- `MainForm.cs` / `.Designer.cs`: conexão e opções de ESP/Legit.
- `OverlayForm.cs`, `AlphaSurface.cs` e `EspRenderer.cs`: janela com transparência por pixel, boxes e linhas suavizados, sem capturar os cliques.
- `GameReader.cs`: entidades visíveis, validação de vida, transforms e projeção de tela.
- `AimLegit.cs`: controlador em C#, validação de campos por token/tipo, aplicação e restauração.
- `GameOffsets.cs`: perfil V8A usado pelo projeto.
- `Memory.cs`: interface de memória e carregamento do backend.
- `Native/`: backend de memória C++ original do Compact, sem Chams ou interface, compilado como DLL e incorporado ao aplicativo.
- `Testes/`: testes sem escrita no jogo, com memória simulada.

O código da tela, da leitura de entidades, do desenho e do Legit está em C#. A dependência nativa existe para reutilizar a conexão de memória do Compact. Na primeira conexão, a DLL incorporada é extraída para `%LOCALAPPDATA%/VZXESP/<hash>`.

## Compilar

Requisitos: Windows x64, .NET SDK 10, MSVC Build Tools 2022 C++ x64 e Windows SDK. O `dotnet build` compila o backend nativo automaticamente quando necessário. O caminho do MSVC pode ser ajustado em `VZXESP/Native/build.cmd`.

Execute `COMPILAR.cmd` ou:

```
dotnet build BASE VZX C#.sln -c Release
dotnet run --project Testes/VZXESP.Tests.csproj -c Release
```

O script local também reconhece o SDK portátil já usado neste computador. `VZX_DOTNET` permite escolher outro executável dotnet.

O EXE leve precisa do **.NET Desktop Runtime 10 x64**. O perfil do jogo não é universal: arquitetura V7A e outras versões não foram portadas neste projeto.

## Verificação

Compilação Release sem avisos/erros. Testes cobrem referências ARM64, campo vizinho preservado, aplicação/restauração, falha de readback, entidade reutilizada, rejeição de schema incorreto, projeção e controles do formulário.

O modo `BASE VZX C#.exe --diagnostico caminho.json` conecta e registra somente leituras; não ativa o Legit. Com a partida ativa, o diagnóstico leu quatro alvos com 200/200 de vida e 12 segmentos de esqueleto cada e a conferência visual mostrou boxes e linhas sobre os alvos. O overlay usa uma superfície ARGB premultiplicada e UpdateLayeredWindow com transparência por pixel. Boxes e linhas são desenhados com antialiasing em coordenadas fracionárias, sem chave de cor. O efeito do Legit sobre acertos dos tiros continua sem confirmação. Não há dados simulados na execução normal do ESP.


ESP Distance: distancia em metros. O seletor de cor controla Box, Linha, Name, Skeleton e Distance; Health preserva as cores por porcentagem. O overlay fica oculto quando o menu de configuracao recebe foco. Suavizacao leve de posicoes, desenho a cada 16 ms e tolerancia de ate 80 ms para falha global de leitura na mesma partida. Entidades removidas nao sao mantidas pela suavizacao. Validado por testes automatizados; conferir movimento e estabilidade no jogo.

Atualizacao: cinco seletores independentes de cores (Box, Linha, Name, Skeleton e Distance), preservando Health. A ESP permanece visivel com o menu aberto; somente os pixels sobre a janela da interface sao recortados. Teste automatizado verifica transparencia dentro e desenho fora da area do menu.


## Regiao do Aim

A lista Regiao do Aim permite escolher Ombro esquerdo (original), Cabeca, Pescoco e Ombro direito. Mantem o mecanismo existente de troca de referencia do quadril, sem girar a camera. Os novos campos sao validados por offset, nome original e tipo IL2CPP. Ao mudar de regiao, restaura o estado anterior antes de aplicar o novo. Testes com memoria simulada verificam selecao, troca, restauracao e rejeicao de campo invalido. Efeito nos tiros ainda nao validado no jogo.


## Alvos da sala de treinamento

O treinamento possui alvos Player_TrainingHumanTarget e Player_TrainingHumanTarget_Stand em listas do jogo local, distintas de Match.Entities (jogadores de rede). TrainingTargets.cs consulta somente as classes de treinamento reconhecidas no perfil ARM64 1.132.1: MNDPBJMLABJ (listas 0x468/0x478) e CKDMNJAIPGD (0x278/0x288). As listas e os tipos dos alvos sao validados, com limites de quantidade/capacidade e eliminacao de duplicados.

Os bonecos passam pelas mesmas verificacoes de avatar visivel, vida e geometria. A equipe de jogadores nao e aplicada aos bonecos neutros. O filtro de avatares invisiveis continua ativo para evitar entidades fantasmas.

Validacao ao vivo na sala: encontrados dois alvos de treinamento a aproximadamente 9 e 10 metros, com vida lida e 12 segmentos de esqueleto cada. Testes automatizados verificam tipos permitidos, duplicados, limites e rejeicao fora do modo de treinamento. A interface simples foi preservada.


## Créditos

- [Discord · VZX](https://discord.gg/fXAC29XEyG)
- [YouTube · @VzxCheats](https://www.youtube.com/@VzxCheats)
