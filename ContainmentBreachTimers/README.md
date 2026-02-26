# ContainmentBreachTimers

Plugin para **SCP: Secret Laboratory** (EXILED/LabAPI) que muestra timers y avisos de eventos importantes del round.

## Funcionalidad

- Muestra countdown para descontaminación de LCZ.
- Avisa sobre eventos de SCP-106 (Pocket Dimension).
- Muestra timers de breach de SCPs.
- Compatible con EXILED y LabAPI.
- HUD personalizable con tiempos y mensajes.

## Configuración

| Opción | Descripción | Default |
|--------|-------------|---------|
| `IsEnabled` | Activa/desactiva el plugin | `true` |
| `Debug` | Muestra logs de depuración | `false` |
| `DeconDisplaySeconds` | Segundos de aviso de descontaminación | `10` |

## Compilación

```bash
dotnet build .\ContainmentBreachTimers\ContainmentBreachTimers.csproj -c EXILED
```

## Instalación

Copiar `ContainmentBreachTimers-EXILED.dll` a `EXILED/Plugins/` y reiniciar el servidor.
