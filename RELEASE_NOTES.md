# Lorea 0.1.19

- Al hacer zoom con la rueda sobre una foto, el punto bajo el puntero se mantiene en su sitio, incluso si la foto está girada o desplazada.

# Lorea 0.1.18

- Lorea respeta la orientación EXIF de las imágenes JPEG y TIFF en el visor y en la tira de miniaturas.

# Lorea 0.1.17

- La instalación y la actualización muestran **Abrir Lorea** en la pantalla final. El visor se abre al pulsar **Finalizar** si marcas esa opción.

# Lorea 0.1.16

- Lorea puede buscar actualizaciones en segundo plano unos 20 segundos después de abrirse. Espera siete días tras una consulta exitosa y 24 horas tras un fallo de conexión.
- El aviso aparece una vez por versión y espera si hay una presentación en curso. **Actualizar** abre el gestor y **No, gracias** deja la descarga pendiente. El botón **Actualizaciones** muestra el punto y el mensaje **Nueva versión disponible**.
- Puedes desactivar la búsqueda automática desde el gestor y seguir comprobando versiones manualmente.

# Lorea 0.1.15

- La política del decodificador habilita únicamente los formatos de imagen autorizados. La lectura de SVG usa límites de complejidad y las miniaturas verifican las marcas HEIF.
- Al abrir una carpeta, Lorea lee el orden del Explorador en segundo plano. El zoom carga el detalle pendiente y el arrastre se detiene al perder la captura del mouse.
- **1:1** usa los píxeles físicos del monitor. Los botones con iconos tienen nombres accesibles y se añadieron atajos para copiar, hacer zoom y controlar la presentación.
- Los vectores Android admiten recortes y opacidad de relleno y trazo. Se corrigió la copia de la tarjeta de error y se reforzó la limpieza de archivos temporales y bibliotecas antiguas.

# Lorea 0.1.14

- El visor y las miniaturas aplican una política de decodificación más restrictiva. Lorea valida los SVG antes de renderizarlos y comprueba las marcas HEIF de los archivos usados para miniaturas.
- Las imágenes se cargan en segundo plano. Si cambias de foto durante la carga, se conserva la última selección. Las miniaturas del visor se generan a menor resolución y los GIF actualizan sus fotogramas sin convertirlos a PNG.
- Un doble clic sobre la foto maximiza el visor desde el modo ventana. Si ya está maximizado, el doble clic ajusta la foto al área visible.
- La ventana de actualizaciones permanece abierta al cambiar de modo. Windows puede ajustar la escala de Lorea por monitor.

Los SVG con bloques de estilo, imágenes incrustadas o referencias a archivos externos se rechazan. Los degradados internos siguen siendo compatibles.

# Lorea 0.1.13

- El instalador distingue las extensiones en la columna **Tipo** del Explorador y conserva las asociaciones ya elegidas para abrir archivos con Lorea.
- El instalador ofrece miniaturas **HEIC y HEIF**. Si el proveedor integrado de Windows solo muestra iconos, hay una opción para dar prioridad a Lorea en la cuenta actual.

# Lorea 0.1.12

- El icono de luna permite elegir **Usar tema del sistema**, **Claro** u **Oscuro**. Lorea recuerda la elección y, en modo Sistema, sigue los cambios de Windows mientras está abierto.
- El modo oscuro se aplica al fondo del visor, los menús y la ventana de actualizaciones.
- La barra de título de las ventanas también cambia con el tema en Windows 10 y Windows 11.

# Lorea 0.1.11

- El botón de encuadre junto a **1:1** centra la foto y la ajusta para verla completa.
- Al abrir una foto, las miniaturas y las flechas siguen el orden de la carpeta abierta en el Explorador. Si esa vista no está disponible, se usa el orden natural por nombre.
- Los archivos SVG y SVGZ conservan su fondo transparente al mostrarse en el visor.

# Lorea 0.1.10

- **Actualizaciones** muestra la versión instalada, las notas de la nueva versión y el progreso de descarga. Puedes seguir usando el visor y elegir cuándo instalar.
- Antes de abrir el instalador, Lorea verifica su SHA-256. Si falla la búsqueda o la descarga, puedes reintentarlo desde la misma ventana.
- Lorea se vuelve a abrir cuando la instalación termina correctamente.
- **Copiar foto** en el menú contextual copia la imagen al portapapeles. **Suprimir** pide confirmación antes de enviar la foto abierta a la Papelera.

# Lorea 0.1.8

## Corrección de varios monitores

Al mover la ventana a otra pantalla y maximizar, el visor sin bordes permanece en ese monitor. Al volver a ventana también se conserva la pantalla. Verificado con una prueba de integración de dos monitores.

## Miniaturas SVG en el Explorador

- Nueva opción de instalación para mostrar el contenido de SVG en lugar del icono del programa.
- Compatible con SVG normales, declaraciones XML antiguas y vectores Android guardados como `.svg`.
- Registro por usuario, sin reemplazar proveedores existentes; se retira el registro propio al desinstalar.
- Procesamiento mediante el aislamiento de miniaturas de Windows, con límites de recursos y tiempo.
- Pruebas del componente y de la API real del Explorador. Los archivos inválidos o con recursos externos conservan el icono de archivo.

No incluye panel de vista previa ni miniaturas para otros formatos. Si ves iconos en caché, actualiza la carpeta con F5.

## Funciones del visor

Visor de imágenes Lorea para Windows x64, con código propio bajo GPL-3.0-only.

- Vista sobre el escritorio oscurecido y modo ventana.
- Zoom suave con rueda o teclado, desplazamiento y memoria de vista por foto durante la sesión.
- Miniaturas, controles que se ocultan automáticamente y presentación con desvanecido.
- GIF animados y formatos adicionales mediante ImageMagick: WebP, HEIC/HEIF, AVIF, SVG, RAW de cámaras y más.
- Precarga de fotos vecinas, caché limitada y carga de detalle al ampliar.
- Instalación para el usuario actual, registro en «Abrir con» y desinstalación desde Windows.

## Descargar y usar

Descarga `Lorea-Setup.exe`. El instalador incluye las dependencias, las licencias y una copia del código propio correspondiente. No necesitas descargar los códecs por separado.

Windows puede mostrar un aviso porque el instalador aún no está firmado digitalmente. Para establecerlo como visor predeterminado, elige Lorea en «Abrir con» o en Aplicaciones predeterminadas de Windows.

`Lorea-source.zip` contiene el código propio y scripts de compilación. `SHA256SUMS.txt` permite verificar ambas descargas.

## Límites conocidos

Proyecto en desarrollo. No se han probado todas las cámaras ni variantes de archivo. Las animaciones distintas de GIF se muestran como imagen fija. La carga de detalle se limita a 24 megapíxeles por bitmap. El programa no edita las fotos originales y no admite PDF ni videos.

Puedes modificar el programa y compartir tu versión, pero no presentarla como una versión oficial de Lorea. Consulta `BRANDING.md`. Las dependencias conservan sus licencias; consulta `THIRD_PARTY_NOTICES.md`.
