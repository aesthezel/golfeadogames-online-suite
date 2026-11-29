# GolfeadoGames Online Suite (`com.golfeadogames.online-suite`)

Paquete UPM modular bajo **Arquitectura Hexagonal (Puertos y Adaptadores)** para juegos multijugador en **Unity 6**, separando el **Plano de Control (SpacetimeDB 2.x)** del **Plano de Datos en Tiempo Real (PurrNet + Relay Agnóstico)**.

## Estructura del Paquete

- `Runtime/Abstractions` (`GolfeadoGames.Online.Abstractions`): Contratos (`ISessionTransportProvider`, `IRoomDirectoryService`, `ISocialPresenceService`, `ICompendiumService`, `IAuthIdentityProvider`, `IVoiceChatService`), DTOs (`VoiceSettingsDTO`, `VoiceServerParticipantState`, etc.) y `OnlineEventBus`. **Cero dependencias externas.**
- `Runtime/TransportAdapters` (`GolfeadoGames.Online.Transports`): Proveedores de transporte y Relay agnóstico (`Local`, `PurrRelay`, y adaptadores condicionales `UnityMPS`, `Steam`, `EOS`, `Composite`). Compila solo con `ONLINE_USE_PURRNET`.
- `Runtime/PurrNetModules` (`GolfeadoGames.Online.PurrNet`): Controlador de sesión, migración de host, expulsiones, `NetworkModules` reutilizables (`PartyFlowModule`, `RosterModule`, `GrabbablePhysicsModule`) y subsistema opt-in de voz `Voice/` (`PurrVoiceService`, `VoiceRosterModule`, `PlayerVoiceBridge`, `IPurrVoiceDriver` + 3 filtros: *Sender* VAD/PTT, *Server* Proximity/Canales, *Receiver* Mute/Ganancia). Voz compila solo con `ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL`.
- `Runtime/SpacetimeBridge` (`GolfeadoGames.Online.Spacetime`): Patrón **Driver Inyectado** (`ISpacetimeCoreDriver`) y adaptadores de salas/presencia. Compila solo con `ONLINE_USE_SPACETIMEDB`.
- `Runtime/Bootstrap` (`GolfeadoGames.Online.Bootstrap`): Punto de entrada único (`OnlineFacade`, incluida propiedad `VoiceChat`), configurador sin código (`OnlineProfileSO`) y `NullProviders` (`NullRoomDirectoryService`, `NullSocialPresenceService`, `NullVoiceChatService`).
- `Editor/` (`GolfeadoGames.Online.Editor`): `OnlineSetupWizard` (diagnóstico de `ONLINE_USE_PURRNET`, `ONLINE_USE_SPACETIMEDB` y `ONLINE_USE_PURRVOICE`), `LatencySimulatorToolbar` y `SpacetimeCodegenMenu`.
- `ServerSubmodules~/`: Submódulos de servidor **SpacetimeDB 2.x en C# (`.NET 10`)** (`OnlineCore.SpacetimeSubmodule` y `OnlineCompendium.SpacetimeSubmodule`), ignorados por Unity gracias a la tilde `~`.

## Cómo Instalar y Compartir en Otro Proyecto de Unity 6

### 1. Instalar el paquete UPM en el proyecto destino

Puedes consumir `com.golfeadogames.online-suite` de cualquiera de estas 3 formas:

1. **Vía repositorio Git independiente (recomendado para multi-proyecto):**
   Sube el paquete limpio a su propio repo (ej. `golfeadogames-online-suite`) con un tag `v1.0.0` y agrégalo en `Packages/manifest.json` del proyecto destino:
   ```json
   "com.golfeadogames.online-suite": "https://github.com/GolfeadoGames/golfeadogames-online-suite.git#v1.0.0"
   ```
2. **Vía carpeta local en disco (desarrollo simultáneo):**
   En `Packages/manifest.json` del proyecto destino (o desde **Window > Package Manager > + > Add package from disk...** seleccionando `package.json`):
   ```json
   "com.golfeadogames.online-suite": "file:../../com.golfeadogames.online-suite"
   ```
3. **Embebido (copia directa):**
   Copiar la carpeta `com.golfeadogames.online-suite` dentro de `Packages/` del proyecto destino (no recibe actualizaciones centralizadas).

### 2. Dependencias opcionales en `Packages/manifest.json` del proyecto destino

Los `.asmdef` de GGOS usan `versionDefines`, así que el paquete compila incluso sin dependencias externas (en modo `NullProviders`). Para habilitar cada capa en el proyecto destino, agrega en su `Packages/manifest.json`:

- **PurrNet (Transporte P2P/Relay y módulos de red):**
  ```json
  "dev.purrnet.purrnet": "https://github.com/PurrNet/PurrNet.git?path=/Assets/PurrNet#release"
  ```
- **SpacetimeDB 2.x (Plano de Control, salas y presencia):**
  ```json
  "com.clockworklabs.spacetimedbsdk": "https://github.com/clockworklabs/com.clockworklabs.spacetimedbsdk.git#v2.16.3"
  ```
- **UniVoice (Chat de voz 3D/2D Opus $0 — requiere `scopedRegistries` de npmjs):**
  ```json
  "scopedRegistries": [
    {
      "name": "npmjs",
      "url": "https://registry.npmjs.org",
      "scopes": [
        "com.adrenak.univoice",
        "com.adrenak.unimic",
        "com.adrenak.concentus-unity",
        "com.adrenak.brw"
      ]
    }
  ]
  ```
  y en `"dependencies"`:
  ```json
  "com.adrenak.univoice": "4.12.0"
  ```

### 3. Configurar el juego nuevo (Unity + Servidor SpacetimeDB)

1. Abre **GolfeadoGames > Online Suite > Setup Wizard** para verificar los símbolos compilados y generar los 4 perfiles `OnlineProfileSO` base.
2. En **Window > Package Manager > GGOS > Samples**, importa `BindingGlueTemplate` si usarás SpacetimeDB.
3. Si el proyecto tiene servidor SpacetimeDB propio en `Server/`, referencia `ServerSubmodules~` en su `.csproj` (ver `Server/ArmedBroke.Server.csproj` como referencia; si el paquete se instala por Git URL, Unity lo descarga en `Library/PackageCache/com.golfeadogames.online-suite@<hash>/`, por lo que para servidor conviene referenciar un Git Submodule o una copia local de `ServerSubmodules~`).

