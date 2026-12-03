# Contrato de segurança do BatteryDesk

Este documento é uma regra obrigatória de arquitetura e revisão. A versão atual do aplicativo é dedicada ao mouse Delux M800 Pro e ao respectivo receptor USB de 2,4 GHz.

## Garantia de comportamento pretendida

BatteryDesk nunca deve executar operações destinadas a alterar o mouse. Não implementar operações que gravem ou mudem configurações, firmware, memória, macros, iluminação, volume interno, modos, pareamento, reset ou estado persistente.

A consulta ativa de bateria é uma exceção estreita: só pode ocorrer após ação e confirmação explícitas do usuário em cada consulta.

## Matriz de operações

| Operação | Regra |
|---|---|
| Enumerar interfaces HID e ler atributos/descritores | Permitido após o usuário iniciar a consulta; acesso desejado zero |
| Ler identificadores e capacidades HID do receptor Delux | Permitido |
| Consultar bateria do Delux M800 Pro | Somente após confirmação específica em cada consulta |
| Ler a última leitura salva e atualizar a interface/bandeja | Permitido; operação local, sem comunicação com o mouse |
| Output Reports para o mouse | Proibido |
| Feature Reports de configuração ou desconhecidos | Proibido |
| Escrita, reset, firmware, macros, iluminação, pareamento ou mudança de modo | Proibido |
| Consulta ativa ou polling em segundo plano | Proibido |

## Exceção estreita: telemetria do Delux

O leitor do Delux M800 Pro é limitado ao receptor identificado por VID/PID `248A:5B2F` e à coleção HID `FF00:0001`. A consulta usa o Feature Report `0C 01 20` exclusivamente para solicitar telemetria de bateria.

O envio exige explicitamente `explicitlyAuthorizedByUser=true`, valor que só pode ser passado após confirmação afirmativa exibida ao usuário em cada consulta. A opção padrão da confirmação é **Não**.

Esse pedido não é um comando de configuração conhecido. Mesmo assim, por envolver envio de dados ao dispositivo, ele não roda sem consentimento explícito. Não adicionar outros Feature Reports, Output Reports ou comandos sem documentação específica e revisão.

## Ícone da área de notificação

O ícone consome somente o último percentual obtido após autorização explícita. Ele não dispara consulta ativa nem faz polling em segundo plano. As preferências e o último percentual autorizado são gravados localmente.

O ícone usa contorno verde quando a última leitura válida é de 20% ou mais e tem até seis horas. Usa contorno vermelho com `!` somente quando a leitura é inferior a 20% e tem até seis horas; o tooltip mostra a porcentagem e o horário. Leituras antigas não ativam o indicador; o tooltip informa que o dado está antigo. O alerta é exclusivamente visual: não usar balões, toasts, sons ou janelas pop-up.

## Revisão obrigatória para qualquer evolução do leitor

Antes de alterar o protocolo:
1. Documentar VID/PID, coleção, report ID, direção e formato.
2. Separar leitura passiva de solicitação ativa.
3. Não implementar comandos desconhecidos ou operações de mutação.
4. Exigir confirmação por operação sempre que qualquer dado for enviado ao periférico.
5. Verificar por revisão de código que não existem caminhos automáticos de escrita.
6. Mostrar claramente na interface o que será lido/enviado, para qual dispositivo e com qual finalidade.

Se não for possível demonstrar que uma operação é exclusivamente de telemetria, ela não deve ser implementada.

## Transparência

Nenhum programa consegue oferecer uma garantia matemática contra defeitos de firmware, drivers ou comportamento inesperado do próprio dispositivo. O compromisso do BatteryDesk é que o código do aplicativo não contenha nem execute funções destinadas a alterar o mouse; a única operação ativa de telemetria exige consentimento explícito e por consulta.