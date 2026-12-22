<p align="center"><img src="assets/logo.png" alt="Logo de BarMonitor" width="64"></p>

<h1 align="center">BarMonitor</h1>

<p align="center">CPU, memoria y GPU siempre a la vista, en la barra de tareas de Windows 11.</p>

<p align="center"><a href="https://github.com/ValentinTarnovsky/BarMonitor/releases/latest"><strong>Descargar para Windows</strong></a> · <a href="#capturas">Ver capturas</a> · <a href="LICENSE">Licencia MIT</a></p>

<p align="center"><img src="docs/screenshots/barra.png" alt="CPU 14%, Memoria 27% y GPU 38% en la barra de tareas" width="150"></p>

BarMonitor muestra el consumo de la PC al lado de la flechita de la barra de tareas, con el mismo estilo que el reloj. No hace falta abrir el Administrador de tareas para saber cómo viene la máquina. Es un solo `.exe` sin instalador, hecho en C# sobre el .NET Framework 4.8 que ya trae Windows.

## Qué podés hacer

- Ver el porcentaje de CPU, memoria y GPU, o solo los que elijas.
- Abrir un panel con el gráfico de los últimos momentos, los GB de memoria en uso y los de la placa de video.
- Darte cuenta de un vistazo cuando algo está alto: el número pasa a amarillo desde 80% y a rojo desde 90%.
- Elegir cada cuánto se actualiza: 0,5, 1, 2 o 5 segundos.
- Arrancar con Windows.

## Capturas

<p align="center"><img src="docs/screenshots/panel.png" alt="Panel con los gráficos de CPU, memoria y GPU y los ajustes" width="300">&nbsp;&nbsp;&nbsp;<img src="docs/screenshots/menu.png" alt="Menú del clic derecho" width="250"></p>

Las capturas las genera la propia app con `BarMonitor.exe --render <carpeta>`, con datos de ejemplo.

## Uso

- Clic izquierdo en los números: abre o cierra el panel. También se cierra con Esc o haciendo clic afuera.
- Clic derecho: menú con los mismos ajustes, el Administrador de tareas y Salir.
- Línea de comandos: `BarMonitor.exe --show`, `--exit`, `--help`.

No deja un icono en la bandeja, porque todo se maneja desde los números. Si ocultás los tres, aparece un icono en la flechita para poder volver a mostrarlos.

## Requisitos

- Windows 11 de 64 bits con .NET Framework 4.8 (viene con Windows).
- Cualquier placa de video: NVIDIA, AMD o Intel.

No hace falta ser administrador.

## Cómo funciona

- **CPU:** `GetSystemTimes`, el tiempo de procesador estándar.
- **Memoria:** `GlobalMemoryStatusEx`, la memoria física en uso.
- **GPU:** los contadores de rendimiento "GPU Engine" de Windows. Se suman los procesos de cada motor (3D, copia, video) y se muestra el más ocupado, igual que el Administrador de tareas.
- **La barra:** Windows 11 no tiene una forma oficial de agregar contenido ahí. BarMonitor crea una ventana transparente dentro de la barra, así se oculta y se mueve con ella. Sigue a la flechita cuando aparecen iconos y vuelve sola si se reinicia el Explorador. No modifica ni inyecta nada en Windows.

Las lecturas se hacen en un hilo aparte, para que la barra nunca tenga que esperar.

## Limitaciones

- Aparece solo en la barra del monitor principal.
- Si hay tantas ventanas abiertas que los botones llegan hasta la flechita, los números quedan encima de los últimos.
- Una actualización grande de Windows puede cambiar la barra por dentro y requerir una versión nueva.

## Compilar

Sin instalar nada: usa el compilador C# que trae Windows.

```
.\build.ps1              # compila bin\BarMonitor.exe
.\build.ps1 -SelfTest    # compila y corre las pruebas automáticas
.\build.ps1 -Install     # compila, copia a %LOCALAPPDATA%\Programs\BarMonitor y arranca
.\build.ps1 -Package     # compila y arma el zip de la release
```

Los ajustes quedan en `%APPDATA%\BarMonitor\settings.json` y el registro en `%LOCALAPPDATA%\BarMonitor\logs\`.

## Desinstalar

```
.\uninstall.ps1                  # app, autoarranque y registros
.\uninstall.ps1 -RemoveSettings  # además borra los ajustes guardados
```

## Licencia

[MIT](LICENSE)
