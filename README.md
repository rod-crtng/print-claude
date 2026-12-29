# Print Claude

Ferramenta de print para quem usa o Claude Code no Windows. Você seleciona a área da tela, o print é salvo numa pasta fixa e o **caminho do arquivo** já fica copiado. É só dar Ctrl+V na conversa e o Claude abre a imagem.

## Instalar

Precisa de Windows 10 ou 11. Não baixa nada além deste projeto: o programa é compilado no seu PC com o compilador que já vem no Windows.

```
git clone https://github.com/rod-crtng/print-claude.git
cd print-claude
.\instalar.bat
```

Sem git: botão **Code > Download ZIP**, extraia numa pasta definitiva e abra o `instalar.bat`.

## Usar

1. **Alt+PageUp** e arraste o mouse sobre a área. Funciona com vários monitores.
2. O print vai para `Downloads\PRINTS`, com data e hora no nome.
3. **Ctrl+V** no Claude Code cola o caminho.

Esc ou botão direito cancela. O ícone de quatro cantos verdes, ao lado do relógio, abre a pasta e fecha o programa.

O Ctrl+V cola o caminho, não a imagem. Para colar imagem em outros apps, continue com a sua ferramenta de print de sempre.

## Trocar o atalho

Botão direito no ícone ao lado do relógio > **Trocar atalho...**, aperte a combinação que quiser e clique em Salvar. Vale na hora. Se outro programa já usa aquela combinação, a janela avisa.

## Trocar a pasta

Crie (ou edite) o arquivo `config.ini` ao lado do `PrintClaude.exe`, com a linha abaixo. Depois clique em **Sair** no ícone e abra o `PrintClaude.exe` de novo.

```
pasta=%USERPROFILE%\Downloads\PRINTS
```

## Atualizar

```
git pull
.\instalar.bat
```

Seu atalho e sua pasta continuam como você deixou.
## Remover

Abra o `desinstalar.bat` e apague a pasta. Seus prints continuam onde estão.

## Privacidade e jogos

O programa não acessa a internet e não monitora o teclado: só registra um atalho no Windows. Mesmo assim, não há garantia de como um anti-cheat reage. Na dúvida, feche antes de jogar.