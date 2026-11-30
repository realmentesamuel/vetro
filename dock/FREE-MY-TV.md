# Free My TV no launcher do Vetro 0.7.3

[Prévia de 1920 × 1080](designer/free-my-tv-1920x1080.png) · [Código da prévia](designer/free-my-tv.html)

Alvo inicial Samsung UN43AU7700GXZD, Tizen 6.0, 1,5 GB. A prévia foi renderizada no Edge, com dados ilustrativos e tipografia de desktop. O resultado no EFL da TV pode diferir.

## Auditoria

- No Free My TV (`0e33f16`), `tizen/build.py` distribui `web/` em um WGT. `web/home.js` monta a tela, `web/tv.js` usa as APIs do widget e `web/data.js` trata cidade, clima e recomendações. A opção de retorno ao Home do WGT observa se o app aberto por ele saiu de primeiro plano. Ela depende do processo e do ciclo de vida do widget. [Free My TV](https://github.com/simbasjungles/free-my-tv)
- No Vetro (`v0.7.3`, `58970ce1f88a4bc87a4544f7386f692c66c7e2d2`), o plugin Launcher supervisiona o processo C# residente. `dock/src/Program.cs` recebe os eventos do Home e apresenta uma janela EFL. O modo Custom Launcher usa `--home-launch` para abrir um app separado. A interface do painel web é uma prévia, enquanto `dock/src/Ui` é o código executado na tela da TV. [Launcher nativo](https://github.com/andrearicci93/vetro/blob/v0.7.3/dock/README.md) · [Vetro 0.7.3](https://github.com/andrearicci93/vetro/releases/tag/v0.7.3)

## Implementação

Em modo **Launcher Vetro**, o Home apresenta `FreeMyTvView` no canvas EFL existente. A tela é construída uma vez por processo e os primeiros favoritos são preparados durante a inicialização. A primeira tela tem relógio, navegação e favoritos mesmo sem rede. A saudação acompanha a hora local da TV e muda às 05:00, 12:00 e 18:00. No topo ficam **TV ao vivo**, **Entradas** e **Controles**, com os símbolos do Free My TV. A partir dos favoritos, pressione ↓ para chegar a **Buscar**, **Todos os apps** e **Samsung Home**. Segure OK em um favorito do catálogo do Vetro para abrir o editor de ordem. Segure OK em um item de **Todos os apps** ou **Entradas** para incluir ou remover da faixa. A busca pelo controle remoto ignora acentos nos nomes.

Quando o catálogo do Vetro inclui o TizenTube, a faixa inicial mostra um único **YouTube** com o ícone vermelho e o ID do TizenTube para lançamento. Se o catálogo tiver os dois apps, a substituição é visual e se aplica à faixa inicial. A biblioteca **Todos os apps** continua usando o catálogo do Vetro, inclusive suas opções de compatibilidade com o TizenTube.

O clima atual vem do Open-Meteo. A seção **Filmes para assistir** consulta apenas o catálogo de filmes do TMDB, com filtros regionais para serviços reconhecidos entre os apps instalados. Cada card mostra título, ano quando disponível e serviço. OK abre o app do serviço. O catálogo, favoritos e preferências são do Vetro. Preferências e chaves do WGT antigo ficam no armazenamento daquele app. [Open-Meteo](https://open-meteo.com/en/docs/geocoding-api) · [TMDB](https://developer.themoviedb.org/reference/discover-movie)

O visual usa um fundo escuro opaco de 480 × 270, painéis retangulares e uma borda ciano para o foco. As imagens são baixadas em `w780` e recortadas para aproximadamente 16:9 preservando a proporção. Em 1080p aparecem até três imagens de recomendação e seis ícones ao mesmo tempo. O cache de JPEG mantém até 12 arquivos. A rede e a gravação do cache ficam fora da thread de interface, e as consultas começam depois do primeiro quadro. O polling da UI para enquanto a tela está fechada, embora requisições em curso possam terminar. Referências visuais do redesenho. [Settle](https://github.com/SherrySingh03/settle) · [Skin do ViktorKav](https://viktorkav.com.br/tutoriais/free-my-tv.html#skins)

## Configuração local

O launcher lê `/home/owner/free-my-tv.local.conf` ao iniciar. Em um ambiente já administrado, grave o arquivo somente na TV com permissão `0600`. Reinicie o Launcher pelo Vetro para aplicar a mudança. A linha de chave fica vazia no exemplo e a credencial real deve permanecer apenas nesse arquivo.

```ini
enabled=true
city=
country=BR
tmdb_region=BR
tmdb_key=
```

`city` aceita o nome da cidade, opcionalmente qualificado pela UF, por exemplo `Campinas, SP`. `country` seleciona o país para o clima. `tmdb_region` seleciona o catálogo do TMDB. `tmdb_key` aceita uma chave v3 ou um token de leitura. A chave fica fora do cache de imagens e dos logs.

## Build e instalação

Execute `dotnet build -c Release dock/Launcher.csproj` para compilar para `netcoreapp3.1`. `dock/build.sh` é o passo oficial do Vetro que copia a DLL e o runtime config para `app/native/dock/`. O empacotador do Vetro recolhe `dock/res/free-my-tv-bg.png` junto com os demais recursos. O pacote instalado precisa incluir o launcher modificado e conservar a identidade e a assinatura aceitas pela TV para uma atualização em lugar. O atualizador do Vetro oficial verifica a assinatura do mantenedor e rejeita builds locais assinados com outra chave. [Atualizador do Vetro](https://github.com/andrearicci93/vetro/blob/v0.7.3/app/docs/UPDATING.md)

Os logs do Apps2Samsung apontaram para o canal SDB existente em `26201`. Ele listou Vetro e Free My TV e permitiu ler a DLL e a configuração de execução. O canal não oferece shell geral e reportou `sdbd_rootperm: disabled`. O painel na porta padrão `8099` não respondeu, e o atualizador oficial exige a assinatura do mantenedor. A instalação da integração ficou pendente. A TV ficou com o firmware e o Host PC IP que já usava.

## Backup e reversão

1. Antes de instalar, mantenha o conjunto original e assinado da TV, a configuração do Vetro e a credencial TMDB local em backups privados. Confirme que o conjunto original pode ser reinstalado pela mesma conexão. Foram salvos localmente os dois arquivos do launcher lidos da AU7700, com SHA-256. A DLL coincidiu com a tag `v0.7.3`; o runtime config da TV teve hash diferente e deve ser preservado. O backup cobre os dois arquivos do launcher.
2. Para voltar à interface do Vetro mantendo o build integrado, defina `enabled=false` no arquivo local e reinicie o Launcher. Para voltar ao Home da Samsung, desative o Launcher no Vetro.
3. Para remover a integração, restaure o Vetro 0.7.3 original usando a mesma via de instalação que aceitou a atualização. Confirme Home, HDMI e acesso ao Vetro após restaurar.

## Medição na TV

A AU7700 já tinha 10 eventos históricos `perf open home` do Vetro original. O tempo interno estimado até o primeiro quadro teve mediana de **44 ms**, p95 de **152,9 ms** pelo método do posto mais próximo e máximo de **152,9 ms**. O histórico mistura eventos sem identificar partidas a frio e retornos. Ele mede a partir do recebimento do evento pelo launcher, sem incluir todo o percurso do controle à tela.

A abertura a frio e o retorno pelo Home na AU7700 estão pendentes. O log `tvlauncher.log` marca `free-my-tv first-home` para o primeiro Home atendido pelo processo e `free-my-tv return-home` para os seguintes. O campo `to first frame ms` usa dois ciclos do animador como aproximação e mede a partir do recebimento do evento pelo launcher. Use uma gravação de pelo menos 120 fps do controle e da tela para medir o caminho completo, incluindo compositor e tempo anterior ao recebimento do evento.

Faça o mesmo teste no Vetro original e na integração, com o mesmo app em primeiro plano. Registre o primeiro Home após uma reinicialização completa, o Home com o processo já residente e o retorno após abrir um app. Para cada condição, registre pelo menos dez amostras, mediana, p95 e maior valor. Anote também se o botão recebeu foco e o consumo de memória privativa do launcher em repouso, após Home e após carregar os cards. O número aproximado de 5 s veio do relato inicial.

## Verificações no desktop

O launcher compilou em `netcoreapp3.1`. Os testes adicionados exercitam navegação sem rede, paginação, lançamento, busca sem acentos, os horários da saudação e a seleção do catálogo de filmes. Quatro testes preexistentes da suíte nativa falharam no Windows ao tentar executar `/bin/sh`. A suíte do painel parou em um teste do atualizador que exige caminhos Unix. A câmera, o EFL da TV, a rede da TV para os provedores e o uso de memória ainda precisam de verificação na AU7700.

## Créditos da prévia

Fotos de [Dawid Zawiła](https://www.pexels.com/photo/beautiful-mountain-valley-landscape-at-sunset-37156675/), [Charmaine](https://www.pexels.com/photo/people-walking-on-street-5182103/) e [Peter Steiner](https://www.pexels.com/photo/a-red-sun-setting-over-the-ocean-with-people-on-the-beach-27274616/), usadas só na prévia sob a [licença Pexels](https://www.pexels.com/license/). Ícones de exemplo e recorte do símbolo de YouTube do [Free My TV](https://github.com/simbasjungles/free-my-tv/tree/0e33f16/web/icons). Os três ícones do topo usam [Material Symbols](res/free-my-tv/LICENSE-material-symbols.txt), conforme os recursos do Free My TV. Marcas pertencem aos respectivos titulares. O produto usa a API do TMDB e é independente do TMDB.
