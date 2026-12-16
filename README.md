# Claudenauta

Um mascote de desktop para Windows que mostra, em tempo real, o estado de cada sessão do [Claude Code](https://claude.com/claude-code). Cada sessão aberta ganha um astronauta animado num canto da tela, sempre visível por cima das outras janelas.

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

- O Claudenauta sobe um servidor HTTP mínimo em `127.0.0.1:47821`.
- Ele registra [hooks](https://docs.claude.com/en/docs/claude-code/hooks) do tipo `http` em `~/.claude/settings.json`. O Claude Code faz POST do evento para esse endereço, sem nenhum script intermediário.
- O PID do processo `claude` é descoberto pelo dono da conexão TCP. Com ele, o app remove a sessão quando o processo morre e, ao clicar no mascote, foca a janela que hospeda a sessão (terminal ou VS Code).

## Requisitos

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Claude Code com suporte a hooks `http`

## Uso

```powershell
# compilar e rodar
dotnet run --project src/Claudenauta

# instalar os hooks no ~/.claude/settings.json (faz backup antes)
dotnet run --project src/Claudenauta -- --install-hooks

# remover os hooks
dotnet run --project src/Claudenauta -- --uninstall-hooks
```

Os hooks também podem ser instalados ou removidos pelo menu de clique direito no mascote. A instalação preserva todos os outros hooks do seu `settings.json`.

Para ter o app sempre disponível, publique-o e coloque um atalho em `shell:startup`:

```powershell
dotnet publish src/Claudenauta -c Release -o "$env:LOCALAPPDATA\Claudenauta\app"
```

## Interação

- **Arrastar:** move o grupo de mascotes.
- **Clique no mascote:** traz a sessão para frente.
- **Clique direito no mascote:** abrir sessão ou dispensar o mascote.
- **Clique direito fora dos mascotes:** instalar/remover hooks ou sair.

## Licença

[MIT](LICENSE)
