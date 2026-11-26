# Shark Tank Judge Agent — Escena en Unity

Escena de Unity del reto de ENDAVA (equipo Tokens de Neil, Modelación de sistemas multiagentes, grupo 305).

## Cómo abrirlo
1. Unity **6000.3.7f1** (URP).
2. En Unity Hub: *Add project from disk* y elegir esta carpeta.
3. Abrir `Assets/Scenes/SharkTank.unity` y darle Play.

La primera vez Unity regenera `Library/`, tarda unos minutos.

## Estructura
- `Assets/Scenes/SharkTank.unity`: la escena.
- `Assets/Scripts/`: clases de la escena (`Emprendedor`, `Juez`, `Fondo`, `Pantalla`, `Marcador`, `Resultado`, `RondaManager`) y la conexión con los agentes (`ServicioCliente`, `LanzadorAgentes`, `FormularioIdea`, `DialogoNovela`, `VozAnimalese`, `CamaraCinematica`).
- `Agentes/`: los 4 agentes (notebooks) y `correr_local.py`.
- `ASSETS.md`: assets usados y su licencia (todos CC0).

## Conexión con los agentes
Al darle **Play**, Unity levanta solo los 4 agentes en la computadora, abre el túnel de **ngrok** y se conecta. No hay que abrir Colab ni copiar URLs.
El emprendedor les habla a los jueces por sus URLs públicas de ngrok.

Lo único que hace falta la primera vez:
1. **Python 3.13** instalado ([python.org](https://www.python.org/downloads/)).
2. **ngrok** instalado (por ejemplo desde Microsoft Store o [ngrok.com](https://ngrok.com/download)). Si no está, pyngrok lo descarga.
3. Las claves en el archivo `Agentes/.env` (no se sube al repo):
   ```
   AZURE_API_KEY=la_clave_del_equipo
   NGROK_AUTH_TOKEN=el_token_de_ngrok_del_equipo
   ```
   Hay un ejemplo en `Agentes/.env.ejemplo`.

El primer Play crea `Agentes/.venv` e instala los paquetes de `Agentes/requirements.txt`, lo que tarda unos 4 minutos. Los siguientes Play conectan en segundos.
El menú de inicio dice **Agentes conectados por ngrok** y muestra la URL pública cuando todo está listo.
Si ngrok no se puede abrir (falta el token, o la misma cuenta ya tiene el túnel abierto en otra computadora o en Colab), los agentes se conectan sin ngrok y el panel lo dice en amarillo con el motivo.

### Cómo se usa
Al darle Play aparece un **menú de inicio** al centro, como en un juego: **Jugar**, **Opciones** y **Salir**. Se maneja con el mouse o con el teclado (flechas, Enter, y Esc para volver). La interfaz usa los mismos marcos pixelados que la caja de diálogo, en oscuro.
**Opciones** tiene voces, música, cámara y los agentes en Colab. Los agentes hablan en español.

1. **Jugar** abre el formulario **Presenta tu idea** (los 7 campos de la HU1). Nombre y descripción son obligatorios; los demás son opcionales pero, si faltan, el emprendedor dirá que no los tiene definidos y los jueces lo castigan. **Usar ejemplo** llena la idea del equipo (Puente) con su pitch, en el idioma elegido; si no se cambia ningún campo, el emprendedor abre con ese pitch y responde con la ficha completa de Puente del notebook 4 (historia, cómo funciona, proyección y lo que aún no está definido). La pantalla del estudio muestra lo que se va escribiendo.
2. **Tu pitch** (opcional): lo que el usuario le dice a los jueces al empezar. Si se deja vacío, el agente emprendedor lo escribe con los datos de la idea.
3. **Iniciar sesión**. Los jueces (financiero, tecnológico y mercado) responden por turnos: preguntan, invierten o se retiran.
   Cada mensaje sale como en una novela visual (estilo Pokémon), con voz estilo Animal Crossing (cada personaje con su tono; se apaga con el botón del globo en la barra de arriba): el personaje que habla aparece de frente y abajo su caja de texto, letra por letra. El emprendedor sale a la izquierda y los jueces a la derecha. Se avanza con **Espacio**, **Enter** o **clic en la caja**. Mientras el siguiente agente piensa, la caja muestra "...".
   Son **3 rondas** (el marcador dice "Ronda N de 3"). En la ronda 3 los jueces ya no preguntan: invierten o se retiran.
   Los jueces saben que es un pitch hablado de una idea en etapa temprana: no piden contratos, documentos, demos ni un MVP, y no tener ventas o pilotos no basta para retirarse. En la ronda 3 invierten (aunque sea con condiciones, que salen en el diálogo) si tus respuestas fueron claras y coherentes.
   Cuando un juez se retira, al terminar de leer su mensaje se levanta, gira y se va caminando hacia la derecha. Si un juez invierte, se queda en la mesa y el emprendedor gana.
   Las respuestas son cortas: jueces ~80 palabras, emprendedor ~100 (y un tope de tokens por si acaso: `MAX_TOKENS` en los notebooks).
   **Tú contestas las preguntas, juez por juez.** Cada juez hace una sola pregunta corta; al terminar de leerla, la caja de diálogo se queda con la pregunta y abajo aparece una línea para escribir. **Enter** o **▶** manda tu respuesta a ese juez (sale en el diálogo como la del emprendedor) y sigue el siguiente juez. Si te atoras, **IA** escribe en la casilla una respuesta sugerida por el agente emprendedor (al azar sale una buena, segura y con plan, o una floja que admite lo que falta); la puedes cambiar y la envías tú con Enter o ▶ (Servicio: `POST /sugerir` la redacta y `POST /responder` la manda).
4. **Ofertas y negociación.** Cuando un juez invierte hace una oferta (monto, % y condiciones) y la partida sigue: los demás pueden competir con otra oferta. Al terminar esa ronda sale el panel **Ofertas**: en cada una puedes **Aceptar** o **Contraofertar** (monto, % y un argumento opcional). El juez acepta tu contraoferta, te hace otra o se va, y los rivales pueden mejorar la suya para quedarse con el trato (Servicio: `POST /negociar`).
   **Al cerrar el trato**, el juez rodea la mesa, el emprendedor baja de la plataforma, se dan la mano, sale confeti y **¡GANASTE!** con el trato. Si lo dejas un rato, los dos se ponen a saltar y bailar.
   Si nadie invierte (o todos se van en la negociación), el emprendedor se pone a llorar y al centro sale **Volver al menú**.
5. Durante la partida, la barra de arriba tiene la ronda y cuatro botones con ícono: voces (globo), música (nota), cámara (cine o fija) y la casa, que regresa al menú. Si algo está apagado, su ícono sale tachado. El aviso de conexión solo aparece si se pierde la conexión con los agentes.

**Música de fondo** (`MusicaFondo`): suena en bucle y baja de volumen cuando un personaje habla. Se apaga con el botón de la nota en la barra (o en Opciones).
El archivo **no está en el repo** porque es la música del programa (con derechos de autor). Para tenerla, cada quien la genera con [yt-dlp](https://github.com/yt-dlp/yt-dlp) y [ffmpeg](https://ffmpeg.org/):
```
yt-dlp --extractor-args "youtube:player_client=android" -f "bestaudio/best" -o original.%(ext)s "https://www.youtube.com/watch?v=hW21weCUZBU"
ffmpeg -i original.mp4 -vn -af "silenceremove=start_periods=1:start_duration=0:start_threshold=-45dB:start_silence=0.02:stop_periods=-1:stop_duration=0.3:stop_threshold=-45dB:stop_silence=0.08,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=44100" -ac 2 -c:a pcm_s16le limpio.wav
ffmpeg -i limpio.wav -c:a libvorbis -q:a 5 musica_shark_tank.ogg
```
y copia `musica_shark_tank.ogg` a `Assets/Resources/Audio/`. Quita los silencios de más de 0.3 s y deja el volumen parejo. Sin el archivo la escena funciona igual, sin música.

**Cámara cinemática** (`CamaraCinematica`): siempre se mueve despacio (acercamiento y vaivén) y cambia de toma en arco, sin atravesar el set.
Antes de la sesión recorre la escena (general, emprendedor, pantalla, jueces). Durante la sesión enfoca a quien habla: el emprendedor queda a la derecha del cuadro y los jueces a la izquierda, para que no los tape su retrato. Mientras los agentes piensan muestra la mesa, sigue al juez que se va caminando y al final regresa a la toma general con el resultado. El botón de la cámara en la barra (o **Opciones → Cámara**) la apaga. Si pierde, se acerca al emprendedor llorando.

### Qué corre por dentro
- `Agentes/1_juez_financiero.ipynb`, `2_juez_tecnologico.ipynb`, `3_juez_mercado.ipynb`: un juez cada uno (FastAPI).
- `Agentes/4_emprendedor_servicio_unity.ipynb`: el emprendedor, que llama a los jueces, y el **Servicio** al que se conecta Unity.
- `Agentes/correr_local.py`: corre el código de esos 4 notebooks sin Colab. Jueces en los puertos 8001-8003, Servicio en el 8000.
- **ngrok**: la cuenta gratis tiene un solo dominio, así que se abre **un** túnel hacia una "puerta" (puerto 8080) que reparte por ruta:
  `https://<dominio>/financiero`, `/tecnologico`, `/mercado` y `/servicio`. El emprendedor llama a los jueces por esas URLs.
  Unity habla con el Servicio por `localhost` para no gastar la cuota gratis de ngrok (20,000 peticiones al mes); `LanzadorAgentes.unityPorNgrok` lo cambia.
  Cómo quedó la conexión se guarda en `Agentes/logs/conexion.json`.
- `LanzadorAgentes` (Unity) arranca `correr_local.py` al darle Play. Los agentes siguen vivos entre un Play y otro, y se cierran solos al cerrar Unity.
- Si algo falla, los mensajes de cada agente quedan en `Agentes/logs/`.

Para probarlo sin Unity:
```
cd Agentes
.venv\Scripts\python correr_local.py
curl http://localhost:8000/estado
```

### Usar Colab en lugar de la computadora
Los mismos notebooks funcionan en Colab:
1. En cada notebook guardar `AZURE_API_KEY` y `NGROK_AUTH_TOKEN` en los secretos de Colab (icono de llave). Con ngrok gratis cada notebook necesita su propia cuenta (error `ERR_NGROK_108`).
2. Correr 1, 2 y 3. Pegar sus URLs en el paso 7 del notebook 4 y correrlo. El paso 10 imprime la URL del Servicio.
3. En Unity abrir **Opciones → Opciones avanzadas**, presionar **Usar agentes en Colab** y pegar esa URL.

### Rutas del Servicio
| Ruta | Qué hace |
|---|---|
| `GET /estado` | Unity revisa si está conectado |
| `POST /iniciar_pitch` | Manda la idea y empieza la sesión. `{"usar_idea_por_defecto": false, "idea": {name, description, target_market, revenue_model, current_traction, investment_needed, use_of_funds, pitch}}` |
| `GET /consultar_historial?desde=N` | Ronda, estado de cada juez, mensajes desde el N y resultado |
| `POST /reiniciar` | Detiene la sesión y limpia todo |

En Unity, `ServicioCliente` hace las peticiones y `RondaManager` actualiza el globo, los jueces, el marcador, la pantalla y el resultado.
`FormularioIdea` es la interfaz (menú de inicio, formulario, opciones, barra con íconos, panel de ofertas, tarjeta al perder y "¡Ganaste!"; `Celebracion` y `Gestos` hacen el apretón de manos y el baile; `BotonMenu` resalta el botón elegido e `Iconos` dibuja los íconos por código). `DialogoNovela` es la caja de diálogo; los retratos están en `Assets/Resources/Retratos/`. `VozAnimalese` genera las voces por código (sin grabaciones); el tono de cada personaje se cambia en `RondaManager` (`vozEmprendedor`, `vozFinanciero`, `vozTecnologico`, `vozMercado`).
Para conectarse a agentes en Colab: **Opciones → Opciones avanzadas**.

Las claves de Azure y el token de ngrok **no** van en este repo.
