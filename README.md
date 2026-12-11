# TaskNotifier

Applicazione Windows che controlla le issue assegnate a te su **Gitea** e ti avvisa con una notifica quando un task è nuovo, quando viene chiuso o quando qualcuno scrive un commento.

## Funzionalità

- Controllo automatico ogni 10 minuti delle issue aperte assegnate a te, su tutti i repository.
- Notifiche Windows per:
  - task nuovi assegnati;
  - task chiusi;
  - nuovi commenti di altri utenti (i tuoi commenti non generano notifiche).
- Elenco dei task aperti con repository e **tag** (le etichette Gitea, con i loro colori).
- Doppio clic su un task: finestra con numero, titolo, link, tag e **commenti**, resi in Markdown.
- Grafici: task aperti nel tempo e aperti/chiusi per giorno, con i dati della cronologia locale.
- Icona nella tray: chiudendo la finestra l'app resta attiva in background.
- Interfaccia in **italiano**, **inglese**, **albanese** e **spagnolo**, cambiabile dal tasto lingua.
- Se Gitea non risponde (per esempio con la VPN spenta) l'app mostra un avviso e riprova al controllo successivo.

## Requisiti

- Windows 10 (19041) o successivo.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) per compilare.
- Un account Gitea con un **token di accesso personale** con i permessi `read:issue` e `read:repository`.

## Compilazione e avvio

```powershell
cd TaskNotifier
dotnet build TaskNotifier.slnx -c Debug
dotnet run --project TaskNotifier\TaskNotifier.csproj
```

Al primo avvio l'app chiede il token. Puoi anche sostituirlo in seguito dalla sezione **Token**.

### Ottenere il token

1. Collegati a Gitea (con la VPN, se necessaria) e accedi con il tuo account.
2. Clicca sul tuo avatar in alto a destra e scegli **Impostazioni**.
3. Vai su **Applicazioni** e cerca la sezione per generare un token di accesso.
4. Dai un nome al token, seleziona `read:issue` e `read:repository` e clicca **Genera token**.
5. Copia il token: Gitea lo mostra una sola volta. Incollalo nella schermata Token dell'app.

La stessa guida è disponibile nella sezione **Token** dell'app. Il token viene cifrato con DPAPI e legato al tuo account Windows: non viene mai salvato in chiaro.

In alternativa, da riga di comando:

```powershell
TaskNotifier.exe --set-token <TOKEN>
```

## Configurazione

L'indirizzo del server Gitea va in `TaskNotifier\TaskNotifier.Core\LocalConfig.cs`. Il file non è nel repository (è in `.gitignore`), quindi va creato a partire dal modello `LocalConfig.example.txt`:

```powershell
cd TaskNotifier\TaskNotifier.Core
copy LocalConfig.example.txt LocalConfig.cs
```

Poi imposta `GiteaBaseUrl` con l'indirizzo del tuo Gitea e ricompila. L'intervallo di controllo è in `AppSettings.cs` (`PollInterval`).

## Struttura del progetto

| Cartella | Contenuto |
| --- | --- |
| `TaskNotifier.Core` | Client Gitea, controllo periodico, cronologia, cifratura del token. Non dipende dall'interfaccia. |
| `TaskNotifier` | Applicazione Avalonia: finestre, tray, notifiche, grafici e traduzioni. |
| `TaskNotifier\Assets\lang` | File di traduzione (`it`, `en`, `sq`, `es`). Per una nuova lingua basta aggiungere un file con le stesse chiavi. |

## Note

- Le notifiche Windows funzionano solo se l'app ha il collegamento "Task Gitea" nel menu Start: lo crea da sola al primo avvio.
- Al primo controllo i task e i commenti già esistenti vengono registrati senza notificarli.
- L'app usa solo l'API di lettura di Gitea: non modifica issue né commenti.
