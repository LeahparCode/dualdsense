<p align="center">
  <img src="docs/icon.png" width="96" alt="Ícone do DualDsense">
</p>

<h1 align="center">DualDsense</h1>

<p align="center">
  <a href="https://leahparcode.onrender.com"><img src="docs/leahpar-code.png" height="22" alt="" align="center"> Leahpar Code</a>
</p>

<p align="center">
  DualSense e DualShock 4 no PC, sem peso.<br>
  Gatilhos adaptativos, luzes, emulação de Xbox 360 e DualShock 4, e compatibilidade com mods feitos para o DSX.
</p>

---

## Por que existe

O DualSenseX gratuito ficou pesado e parado no tempo. O DualDsense foi escrito do zero para fazer o essencial muito bem, gastando o mínimo do seu PC:

- **~1 MB** no download da versão leve. Sem fundos animados, sem anúncios, sem atualizador rodando o tempo todo.
- **Vive na bandeja.** Ao fechar a janela ela é destruída de verdade e a memória volta para o Windows; só a ponte com o controle continua rodando.
- **Sem polling.** A leitura do controle espera o próximo relatório do próprio controle, e a escrita só acontece quando algo muda (cor, gatilho, vibração).
- **Nada de administrador.** O app roda como usuário comum. Só o HidHide (opcional) pede permissão, e só quando você ativa.
- **Feito para ser usado com teclado e leitor de tela:** todos os controles têm nome acessível, e `Ctrl+1` a `Ctrl+6` trocam de seção.

## Recursos

| | |
|---|---|
| **Conexão** | USB e Bluetooth, detecção automática ao conectar e desconectar, vários controles ao mesmo tempo |
| **Controles** | DualSense, DualSense Edge e DualShock 4 (1ª e 2ª geração e o adaptador sem fio da Sony). No DualShock 4 funcionam botões, analógicos, touchpad, giroscópio, vibração, barra de luz e bateria; ele não tem gatilhos adaptativos, LEDs de jogador nem botão de microfone |
| **Gatilhos adaptativos** | Resistência, arma semiautomática e automática, arco, galope, máquina, vibração, predefinições (suave a travado, GameCube, serrilhado) e modo avançado com valores crus |
| **Luzes** | Cor da barra de luz, barra mostrando a bateria, LEDs de jogador, brilho e LED do microfone |
| **Emulação** | Xbox 360 (máxima compatibilidade) ou DualShock 4 (com giroscópio, acelerômetro e touchpad), zona morta radial, intensidade da vibração |
| **Jogos e mods** | Servidor UDP compatível com os mods do DSX/DualSenseX v2 e modo "arquivo de texto" do DualSenseX 1.x |
| **Perfis** | Quantos quiser, troca rápida pela janela ou pelo menu da bandeja |
| **Bateria** | Percentual no ícone da bandeja, aviso de bateria fraca, desligamento automático do Bluetooth após X minutos parado |
| **Microfone** | O botão de microfone do controle pode ligar e desligar o microfone do Windows (o LED acompanha) |
| **HidHide** | Esconde o DualSense original dos jogos para evitar comandos em dobro |

## Instalação

1. Baixe na página de [Releases](../../releases):
   - **`DualDsense.exe` (leve, ~1 MB):** precisa do [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) instalado.
   - **`DualDsense-completo.zip`:** já traz o .NET dentro. Maior, mas não precisa instalar nada.
2. Para a emulação de Xbox 360 / DualShock 4, instale o driver [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/latest).
3. Opcional: para esconder o controle original dos jogos, instale o [HidHide](https://github.com/nefarius/HidHide/releases/latest) e reinicie o Windows.
4. Abra o `DualDsense.exe` e conecte o controle por cabo ou Bluetooth. Ele aparece sozinho.

**Requisitos:** Windows 10 ou 11, 64 bits.

As configurações ficam em `%APPDATA%\DualDsense\settings.json` (texto legível, pode ser copiado entre PCs).

## Para jogos e mods

### UDP (formato do DSX v2)

O DualDsense escuta em `127.0.0.1:6969` (porta configurável) e entende o mesmo JSON dos mods feitos para o DSX/DualSenseX:

```json
{"instructions":[
  {"type":1,"parameters":[0,2,13,0,8]},
  {"type":2,"parameters":[0,255,64,0]}
]}
```

- `type`: 1 gatilho, 2 cor da barra, 3 LEDs de jogador, 4 limiar do gatilho, 5 LED do microfone, 6 LEDs de jogador (nova revisão), 7 voltar às configurações do usuário.
- Gatilho: `[controle, lado (1 = L2, 2 = R2), modo, parâmetros…]`, com os mesmos modos e faixas do DSX v2.
- A resposta tem o mesmo formato (`Status`, `TimeReceived`, `isControllerConnected`, `BatteryLevel`).
- Com a opção de compatibilidade ligada, a porta também é gravada em `C:\Temp\DualSenseX\DualSenseX_PortNumber.txt`, onde os mods do DSX a procuram. Feche o DSX antes, porque os dois usam a mesma porta.

### Arquivo de texto (DualSenseX 1.x)

Jogos antigos escrevem um `.txt` com linhas como `LeftTrigger=Resistance` e `ForceLeftTrigger=(0)(8)` e abrem o app por um `.bat`. Funciona igual: no `.bat` do jogo, troque `DualSenseX.exe` por `DualDsense.exe`. Os argumentos são os mesmos:

```bat
START /B DualDsense.exe --GameName MeuJogo --FileLocation "%~dp0gatilhos.txt"
```

Se o DualDsense já estiver aberto, a segunda chamada entrega o arquivo à janela que já está rodando.

## Compilar

Precisa do [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet test tests/DualDsense.Tests
```

```bash
dotnet publish src/DualDsense.App -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o publish/leve
```

O núcleo (`DualDsense.Core`) não depende do Windows e é todo coberto por testes; dá para compilar e testar no Linux. O app (`DualDsense.App`) é Windows Forms e compila em qualquer sistema com `EnableWindowsTargeting`, mas só roda no Windows. A cada push, o GitHub Actions compila, testa, abre o app num Windows real e guarda capturas de cada tela nos artefatos.

### Estrutura

```
src/DualDsense.Core      protocolo do DualSense, efeitos de gatilho, emulação (puro, testável)
  Protocol/              relatórios de entrada e saída, CRC do Bluetooth
  Triggers/              efeitos adaptativos e modos compatíveis com o DSX
  Emulation/             mapeamento Xbox 360 e relatório do DualShock 4 virtual
  GameBridge/            UDP e arquivo de texto dos jogos
  Control/               composição perfil + jogo + testes, detecção de inatividade
  Settings/              perfis e configurações em JSON
src/DualDsense.App       app Windows: HID, ViGEm, bandeja, interface
tests/DualDsense.Tests   testes do núcleo
tools/                   ícone e teste de fumaça
```

## O que não faz (ainda)

- Áudio e vibração háptica gerada pelo som (o "haptic feedback" de verdade, que usa o canal de áudio do controle).
- Mapear botões para teclado e mouse.
- Usar o touchpad como mouse.

## Aviso

O DualDsense é um projeto independente da Leahpar Code. Não é afiliado, patrocinado nem endossado pela Sony Interactive Entertainment, nem pelo DSX/DualSenseX ou seus autores, e não contém código deles: o DualSenseX tem código fechado, e este programa foi escrito do zero a partir do protocolo público do DualSense e da interface documentada para jogos. DualSense, DualShock e PlayStation são marcas da Sony Interactive Entertainment.

Bibliotecas de terceiros: veja [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

---

<p align="center">
  Desenvolvido por
  <a href="https://leahparcode.onrender.com"><img src="docs/leahpar-code.png" height="22" alt="" align="center"> <b>Leahpar Code</b></a>
  · © 2026
</p>
