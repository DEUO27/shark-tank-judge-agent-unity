# Shark Tank Judge Agent — Escena en Unity

Escena de Unity del reto de ENDAVA (equipo Tokens de Neil, Modelación de sistemas multiagentes, grupo 305).

## Cómo abrirlo
1. Unity **6000.3.7f1** (URP).
2. En Unity Hub: *Add project from disk* y elegir esta carpeta.
3. Abrir `Assets/Scenes/SharkTank.unity` y darle Play.

La primera vez Unity regenera `Library/`, tarda unos minutos.

## Estructura
- `Assets/Scenes/SharkTank.unity`: la escena.
- `Assets/Scripts/`: clases de la escena (`Emprendedor`, `Juez`, `Fondo`, `Pantalla`, `GloboDialogo`, `Marcador`, `Resultado`, `RondaManager`).
- `ASSETS.md`: assets usados y su licencia (todos CC0).

## Estado
La escena usa datos de ejemplo (EcoTrack). En la semana 4 se conecta al Servicio (FastAPI + ngrok).
Las claves de Azure y el token de ngrok **no** van en este repo.
