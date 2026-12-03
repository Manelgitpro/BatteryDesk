# BatteryDesk v0.8.1

Aplicativo desktop para Windows 10/11, desenvolvido em C#/.NET 10 e WPF, dedicado ao monitoramento da bateria do mouse **Delux M800 Pro** pelo receptor USB de 2,4 GHz.

## Escopo desta versão

- Interface desktop dedicada ao Delux M800 Pro.
- Identificação do receptor compatível por VID:PID `248A:5B2F`.
- Enumeração HID com acesso desejado zero para identificar interfaces e ler descritores/capacidades.
- Consulta de bateria pelo receptor USB de 2,4 GHz.
- Exibição do percentual real e do estado de carga quando o receptor retorna dados válidos.
- Preferência para exibir o mouse na área de notificação do Windows.
- Ícone da bandeja com a última leitura autorizada; não há consulta automática nem polling em segundo plano.
- Ícone nativo da bandeja com contorno verde no estado normal e contorno vermelho com ponto de exclamação quando uma leitura recente informa bateria abaixo de 20%. A porcentagem exata e o horário aparecem ao passar o mouse sobre o ícone.
- Leituras com mais de seis horas são identificadas como antigas e não acionam o alerta de bateria baixa.
- Menu do ícone para abrir o BatteryDesk ou sair do aplicativo.

## Consulta de bateria e consentimento

Cada consulta ativa exige confirmação específica do usuário. O leitor envia o Feature Report HID `0C 01 20` para solicitar telemetria de bateria do receptor Delux identificado. A solicitação não se destina a alterar configurações, perfis, firmware, iluminação, pareamento ou modos do mouse.

Se o usuário escolher **Não**, nenhum pacote é enviado ao receptor. A opção padrão da confirmação é Não.

O protocolo usa uma solicitação ativa de telemetria; por isso, o projeto não afirma que qualquer comunicação ativa seja matematicamente isenta de efeitos colaterais. O escopo do código é estritamente o pedido de telemetria de bateria, com autorização por consulta.

## Alerta visual na bandeja

O alerta é somente visual:
- Menos de 20%: o ícone recebe um círculo vermelho com `!`.
- 20% ou mais: o ícone permanece normal.
- Leitura com mais de seis horas: o tooltip indica que o dado está antigo e o alerta não é exibido.
- Sem leitura válida: o ícone apresenta `--`.

O BatteryDesk não exibe notificações do Windows, balões, sons ou janelas pop-up para bateria baixa. A bandeja usa somente os dados já armazenados localmente e nunca consulta o receptor por conta própria.

Quando o ícone está ativado, minimizar ou fechar a janela mantém o BatteryDesk na área de notificação. Clique duas vezes no ícone ou use o menu de contexto para reabrir a janela ou sair do aplicativo.

## Dados locais

As preferências e a última leitura autorizada ficam em `%LOCALAPPDATA%\BatteryDesk\TrayPreferences.json`. Nenhum dado de bateria é enviado para serviços externos.

## Contrato de segurança

O BatteryDesk não deve executar operações destinadas a alterar um periférico. É proibido implementar gravação ou mudança de configurações, firmware, memória, macros, iluminação, volume interno, modos, pareamento, reset ou estado persistente.

### Operações permitidas
- Enumerar interfaces HID e ler atributos/descritores com acesso desejado zero, quando o usuário inicia uma consulta.
- Solicitar telemetria de bateria do receptor Delux M800 Pro somente após confirmação explícita em cada consulta.
- Exibir e persistir localmente a última leitura autorizada.
- Atualizar o ícone com base em dados já disponíveis, sem comunicação com o mouse.

### Operações proibidas
- Alterar configurações, perfis, macros, iluminação, volume interno, modos, memória ou pareamento do mouse.
- Gravar ou atualizar firmware, executar reset ou mudar modos de conexão.
- Enviar Output Reports, comandos de configuração ou Feature Reports desconhecidos.
- Executar consulta ativa de bateria automaticamente ou em segundo plano.
- Apresentar estimativas ou valores fictícios como se fossem leituras reais.

Qualquer evolução do leitor deve documentar VID/PID, coleção, report ID, direção, formato e finalidade. Se não houver base suficiente para demonstrar que uma operação é exclusivamente telemetria, ela não deve ser implementada.

## Compilar e publicar

O workflow **Build BatteryDesk for Windows** compila e publica uma versão autocontida para Windows x64 em cada push para `main`. O artefato `BatteryDesk-windows-x64` fica disponível na execução do GitHub Actions por 14 dias.

Requer Windows 10/11. O executável publicado é autocontido e não exige instalar o .NET.