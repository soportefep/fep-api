# Normas de trabajo con GitHub y el servidor

Valen para los dos repositorios, `padelfederacion-web` y `fep-api`, y para todas las sesiones. Este archivo está igual en
los dos: si se cambia en uno, se cambia en el otro.

## Todo va a `main`

- Desde el 17/12/2026 solo se trabaja en `main`. Las ramas `angela-v` e `iñigo-v` ya no se usan: no crearlas, no subir
  nada a ellas ni abrir PR desde ellas.
- La rama `iñigo-v` y la copia de trabajo del compañero las pasa él a `main`: no tocarlas ni borrarlas desde aquí.
- En `main` escribe más de una persona. Nunca se da por hecho que la copia local está al día.
- Solo se hace commit o se sube cuando se pide.

## Antes de subir a GitHub

1. `git fetch --prune origin` y mirar qué hay nuevo: `git log --oneline HEAD..origin/main` y
   `git diff --stat HEAD...origin/main`.
2. Si hay cambios ajenos, leer el diff de los archivos que también se han tocado aquí, entender qué hacen y adaptar lo
   propio para que convivan las dos cosas. No quedarse con una versión entera («ours» o «theirs») sin revisarla.
3. Hacer commit solo de lo propio, con los archivos por su nombre (no `git add -A`: puede haber trabajo a medias de otra
   sesión), y traer lo nuevo con `git pull --no-rebase origin main`. Si hay un conflicto que obliga a elegir entre dos
   comportamientos, preguntar.
4. Compilar y pasar las pruebas (`dotnet test`) con todo ya unido. Si algo falla, no se sube.
5. `git push origin main`. Si lo rechaza porque ha entrado algo nuevo, volver al paso 1. Nunca `--force`.
6. Los repositorios son públicos: ni claves, ni datos personales, ni documentos internos.

## Antes de preparar algo para el servidor

1. Repetir la revisión de GitHub (pasos 1 y 2) en **los dos** repositorios, aunque solo se publique uno: la web depende de
   la API.
2. Mirar qué archivos se han modificado, añadido o eliminado desde la última publicación
   (`git diff --name-status <último commit publicado> origin/main`). Si no se sabe cuál fue, decirlo y comparar con lo que
   hay en la carpeta de publicación.
3. Publicar desde `main` al día, con lo del compañero incluido. Si lo que se publica lleva cambios sin subir a GitHub,
   avisar antes.
4. Quitar también de la carpeta de publicación lo que se haya eliminado en GitHub, sin tocar la configuración de
   producción (`appsettings*.json`, `web.config`, `app_offline.htm`, `logs`).
5. Al terminar, decir qué commit se ha publicado, qué archivos hay que subir, cuáles hay que borrar del servidor y qué
   cambios del compañero van incluidos.
