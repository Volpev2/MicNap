# MicNap

Una piccola app per la barra delle notifiche di Windows che **mette a nanna tutti i microfoni** con un clic. È un vero muto per tutto il sistema, non il pulsante muto di una sola app.

- Microfono **verde** = il microfono è sveglio.
- Microfono **rosso** = il microfono dorme (è muto): ogni app riceve silenzio.
- **Clic sinistro** sull'icona, oppure **Ctrl+Alt+M** da qualunque app: mette a nanna o sveglia il microfono.
- **Clic destro**: un menu con "Put mic to sleep / Wake up mic" (metti a nanna / sveglia il microfono), "Start with Windows" (avvia con Windows), il cursore **Sound volume** (volume del suono) e "Quit" (esci).
- Un piccolo **tic** conferma ogni cambio: più grave quando il microfono va a nanna, più acuto quando si sveglia. Il volume si regola con il cursore (tutto a sinistra = spento) e MicNap se lo ricorda.
- Se passi il mouse sull'icona vedi lo stato e quanti microfoni ha trovato.

**Sito:** [volpev2.github.io/MicNap](https://volpev2.github.io/MicNap/)

| Sveglio | A nanna |
| --- | --- |
| ![Icona di MicNap nella barra, verde: microfono sveglio](docs/images/tray-awake.png) | ![Icona di MicNap nella barra, rossa: microfono a nanna](docs/images/tray-napping.png) |

![Il menu del clic destro](docs/images/menu-dark.png)

L'app è in inglese. Questa pagina è la traduzione italiana di [README.md](README.md).

## Scaricare e installare

1. Scarica `MicNap.exe` dall'[ultima versione pubblicata](../../releases/latest).
2. Fai doppio clic sul file e poi su **Install**.

Dopo l'installazione MicNap:
- è nel menu Start e in **Impostazioni → App → App installate**;
- parte da solo quando accendi il PC;
- mostra la sua icona vicino all'orologio. Se l'icona finisce tra quelle nascoste (la freccina **^**), trascinala accanto all'orologio.

- Per **aggiornare**: scarica la nuova versione e fai doppio clic sul file, poi su **Update**. Le impostazioni restano come sono.
- Per **disinstallare**: Start → **App installate** → **MicNap** → **⋯** → **Disinstalla**. MicNap risveglia i microfoni e cancella tutto quello che aveva creato.

### Cosa serve

- Windows 10 o 11, a 64 bit.
- Il [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). Non serve se scarichi dalla pagina della versione il file più grande, "self-contained", che lo contiene già.

### "Windows ha protetto il PC"

MicNap non ha ancora una firma digitale. Per questo la prima volta Windows SmartScreen può mostrare un avviso. Clicca **Ulteriori informazioni → Esegui comunque**.

L'avviso compare perché il file è nuovo e Microsoft non lo conosce, non perché ci sia qualcosa che non va. Tutto il codice è in questo repository, e ogni versione viene compilata da questo codice da GitHub Actions.

## Come funziona

MicNap usa l'interruttore "muto" di Windows su **tutti i microfoni attivi**, non solo su quello predefinito. È lo stesso interruttore che trovi in Impostazioni → Sistema → Audio → proprietà del microfono (tecnicamente si chiama Core Audio).

- Se un'app o Windows risveglia un microfono che MicNap ha messo a nanna, MicNap lo rimette subito in muto. In più, per sicurezza, ricontrolla ogni 10 secondi.
- Un microfono collegato dopo (per esempio delle cuffie USB) prende subito lo stato attuale.
- All'avvio MicNap legge lo stato vero dei microfoni. Se sono già tutti in muto parte "a nanna", altrimenti parte "sveglio".
- Quando risvegli il microfono, MicNap toglie il muto a **tutti** i microfoni, anche a uno che avevi messo in muto a mano prima.
- Se chiudi MicNap, i microfoni restano come sono: Windows ricorda il muto anche dopo il riavvio.

## Sicurezza e privacy

- MicNap usa i **permessi normali** del tuo utente (manifest `asInvoker`): non chiede mai di essere amministratore.
- **Nessun accesso a Internet**, nessuna telemetria (cioè niente statistiche d'uso inviate), nessun dato raccolto o salvato. I dettagli sono in [PRIVACY.md](PRIVACY.md).
- Mentre lavora non scrive file, tranne un piccolo registro degli errori sul PC (`%LOCALAPPDATA%\MicNap\error.log`) se qualcosa va storto. Quello che crea l'installazione sta tutto nel tuo profilo utente, e la disinstallazione lo toglie tutto:
  - il programma: `%LOCALAPPDATA%\Programs\MicNap\MicNap.exe`;
  - l'icona nel menu Start: `%APPDATA%\Microsoft\Windows\Start Menu\Programs\MicNap.lnk`;
  - la voce in App installate: `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\MicNap`;
  - le impostazioni: `HKCU\Software\MicNap` → `Hotkey`, `SoundVolume` e `Initialized`;
  - l'avvio con Windows: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` → `MicNap`. C'è solo finché "Start with Windows" è attivo, e il percorso è tra virgolette.
- Può girare una sola copia per volta.
- Nessuna libreria esterna: solo .NET e le API di Windows.

Per segnalare un problema di sicurezza leggi [SECURITY.md](SECURITY.md).

## Cambiare la scorciatoia

La scorciatoia è salvata nel registro: è il valore `Hotkey` in `HKCU\Software\MicNap`.

Esempio: per usare Ctrl+Shift+F9, scrivi questo comando in una finestra PowerShell aperta dal menu Start:

```powershell
Set-ItemProperty -Path HKCU:\Software\MicNap -Name Hotkey -Value 'Ctrl+Shift+F9'
```

Poi chiudi MicNap con "Quit" e riaprilo.

Come si compone la scorciatoia:
- almeno un tasto modificatore tra `Ctrl`, `Alt`, `Shift` e `Win`;
- più un tasto: una lettera, una cifra, un tasto da `F1` a `F12`, e così via.

Se la scorciatoia non è valida o la usa già un'altra app, MicNap mostra un avviso. Il clic sull'icona continua comunque a funzionare.

> Installa MicNap e cambia la scorciatoia sempre da Esplora file o da una finestra PowerShell aperta dal menu Start. Se usi un comando lanciato dentro un'altra app che isola i programmi (per esempio Claude), Windows salva le impostazioni in una copia privata di quell'app, e MicNap non le vede.

## Compilare dal codice

Serve il [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Si installa con questo comando:

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
```

Poi, dalla cartella del progetto, scrivi:

```powershell
dotnet run --project tests/MicNap.Tests -c Release
dotnet publish MicNap.csproj -c Release -o publish
```

Il risultato è un solo file piccolo, `publish\MicNap.exe`. Fai doppio clic sul file in Esplora file per installarlo.

La tabella con cosa fa ogni file del codice è in [README.md](README.md#build-from-source).

## Come è fatto MicNap

MicNap è stato costruito con l'AI. Il codice l'ha scritto Claude (Anthropic), con Claude Code, sotto la guida di Luca Protti. Luca ha deciso cosa fa l'app e come appare, ha rivisto le modifiche e ha provato ogni versione sul suo PC. Ogni modifica passa dagli stessi test automatici e controlli del codice di qualsiasi contributo. Hai trovato qualcosa di strano? Apri una segnalazione.

## Contribuire

I contributi sono benvenuti. Leggi [CONTRIBUTING.md](CONTRIBUTING.md) e il [Codice di condotta](CODE_OF_CONDUCT.md), entrambi in inglese.

## Licenza

MicNap è distribuito con la [Licenza Apache 2.0](LICENSE).
Il nome "MicNap" e l'icona di MicNap non sono coperti da questa licenza: vedi [TRADEMARKS.md](TRADEMARKS.md).
