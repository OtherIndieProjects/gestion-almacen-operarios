# Gestión almacén de operarios

Cliente de escritorio y Android para el trabajo de nave: recepción, ubicación, preparación y expedición.

Trabaja contra [Logi Compass](https://github.com/OtherIndieProjects/logi-compass). El servidor guarda el stock y los documentos. Esta aplicación es el puesto del operario. El departamento sale de la ficha de empleado (productos o vehículos). Sin departamento, las listas salen vacías.

## Requisitos

- Servidor **Logi Compass** en marcha (API en `http://127.0.0.1:5088` por defecto).
- Usuario con los permisos de nave que correspondan a su puesto.

## Descargas

| | Archivo |
| --- | --- |
| Windows (puesto) | [`dist/pc/GestionAlmacenOperarios.PC.exe`](dist/pc/GestionAlmacenOperarios.PC.exe) |
| Android (campo) | [`dist/android/com.gestionalmacenoperarios-Signed.apk`](dist/android/com.gestionalmacenoperarios-Signed.apk) |

## Uso

1. Arranca el servidor de Logi Compass.
2. Abre el `.exe` o instala la APK.
3. Inicia sesión con tu usuario de Logi.

La pistola escribe en el campo de lectura. Una báscula, un cubicador o un infrarrojo que dejen una línea de texto se clasifican en Logi y se muestran en pantalla. Si la báscula habla por puerto serie, indica `COMn` en el puesto; si está vacío, no se abre ningún puerto.

Hace falta Logi Compass en el puerto 5088.
