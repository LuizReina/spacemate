# SpaceMate

Um mascote de desktop para Windows que mostra, em tempo real, o estado de cada sessão do [Claude Code](https://claude.com/claude-code). Cada sessão aberta ganha um mascote animado num canto da tela, sempre visível por cima das outras janelas.

## Estados

| Estado | Quando |
|---|---|
| **dormindo** | sessão aberta e ociosa, ou concluída há mais de 10 min |
| **pensando** | depois de você enviar um prompt ou quando uma ferramenta termina |
| **trabalhando** | enquanto uma ferramenta roda (mostra qual) |
| **precisa de você!** | pedido de permissão ou outra entrada pendente |
| **concluído** | fim do turno, com uma bandeirinha |
| **erro** | o turno terminou com erro de API |

Os estados "concluído", "precisa de você" e "erro" tocam um som do sistema.

## Como funciona

- O SpaceMate sobe um servidor HTTP mínimo em `127.0.0.1:47821`.
- Ele registra [hooks](https://docs.claude.com/en/docs/claude-code/hooks) do tipo `http` em `~/.claude/settings.json`. O Claude Code faz POST do evento para esse endereço, sem nenhum script intermediário.
- O PID do processo `claude` é descoberto pelo dono da conexão TCP. Com ele, o app remove a sessão quando o processo morre e, ao clicar no mascote, foca a janela que hospeda a sessão (terminal ou VS Code).

## Stack

Tudo .NET/Windows nativo, sem pacotes NuGet de terceiros.

- **C# / .NET 10** (`net10.0-windows`) com **WPF**: janela transparente, sem borda e sempre no topo.
- **Servidor HTTP local** (`HookServer.cs`): `TcpListener` em `127.0.0.1:47821`, JSON via `System.Text.Json`.
- **Integração com o Claude Code** (`HooksInstaller.cs`): hooks do tipo `http` em `~/.claude/settings.json`.
- **Estados** (`Session.cs`): máquina de estados que mapeia os eventos dos hooks.
- **Desenho e animação** (`PixelArt.cs`, `Astronaut.cs`): personagens em pixel art e astronauta vetorial, todos desenhados em código, sem imagens.
- **Sons** (`Sounds.cs`): `System.Media` com os `.wav` padrão do Windows.
- **Win32 via P/Invoke** (`ProcessTools.cs`): `iphlpapi.dll` (dono da conexão TCP → PID do `claude`), `kernel32.dll` (árvore de processos → terminal ou VS Code) e `user32.dll` + `System.Windows.Automation` (achar e focar a janela).

## Requisitos

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Claude Code com suporte a hooks `http`

## Uso

```powershell
# compilar e rodar
dotnet run --project src/spacemate

# instalar os hooks no ~/.claude/settings.json (faz backup antes)
dotnet run --project src/spacemate -- --install-hooks

# remover os hooks
dotnet run --project src/spacemate -- --uninstall-hooks
```

Na primeira abertura, o app pede permissão para instalar os hooks; sem eles, o SpaceMate não funciona. Também dá para conectar ou desconectar pelo menu de clique direito no mascote. Se `CLAUDE_CONFIG_DIR` estiver definida, o `settings.json` dessa pasta é usado. A instalação preserva todos os outros hooks do seu `settings.json`.

Para ter o app sempre disponível, publique-o e coloque um atalho em `shell:startup`:

```powershell
dotnet publish src/spacemate -c Release -o "$env:LOCALAPPDATA\SpaceMate\app"
```

## Interação

- **Arrastar:** move o grupo de mascotes.
- **Clique no mascote:** traz a sessão para frente.
- **Clique direito no mascote:** abrir sessão, dispensar o mascote, trocar de skin (astronauta, gatos, capivara, homem das cavernas e outros), conectar/desconectar do Claude Code ou sair.

## Licença

[MIT](LICENSE)
