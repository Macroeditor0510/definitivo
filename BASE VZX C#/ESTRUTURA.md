# Estrutura do projeto

- `VZXESP/MainForm.cs`: eventos, conexao e controles da interface.
- `VZXESP/MainForm.Designer.cs`: posicionamento e criacao dos controles Windows Forms.
- `VZXESP/Session.cs`: atualizacao dos dados em segundo plano.
- `VZXESP/GameReader.cs`: leitura e validacao dos dados do jogo.
- `VZXESP/GameOffsets.cs`: offsets utilizados pelo leitor.
- `VZXESP/GameWindow.cs`: localizacao da janela e da area de desenho.
- `VZXESP/OverlayForm.cs`: ciclo de desenho e recorte da interface.
- `VZXESP/EspRenderer.cs`: desenho dos elementos da ESP.
- `VZXESP/EspColors.cs`: cores independentes dos elementos.
- `VZXESP/FrameSmoother.cs`: suavizacao das posicoes.
- `VZXESP/AlphaSurface.cs`: superficie com transparencia por pixel.
- `VZXESP/Memory.cs`: acesso ao backend nativo.
- `VZXESP/AimLegit.cs`: logica existente do Legit.
- `VZXESP/Native/`: backend C++.
- `Testes/`: verificacoes automatizadas.

## Formatacao

`.editorconfig` define o estilo C# e `.clang-format` define o estilo C++.

Para formatar C#: `dotnet format BASE VZX C#.sln whitespace`.
Para verificar: `dotnet format BASE VZX C#.sln whitespace --verify-no-changes`.
Para executar testes: `dotnet run --project Testes/VZXESP.Tests.csproj -c Release`.
