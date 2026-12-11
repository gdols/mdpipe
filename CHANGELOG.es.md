# Novedades

Lo que ha cambiado en cada versión, contado sin tecnicismos. Es la versión en español de
[CHANGELOG.md](CHANGELOG.md), y la que enseña la ventana de novedades en un Windows en español.

## 1.0.0 - 2026-12-04

- **Privado o con conexión, tú eliges.** MdPipe es privado salvo que digas lo contrario, y ahora
  está garantizado: el conversor no tiene red, se le corta a nivel de sistema, así que ni un byte
  de tus documentos puede salir ni por error. Una ventana nueva de Opciones permite activar, una a
  una, las cosas que necesitan conexión: convertir páginas web y vídeos de YouTube, y leer imágenes
  y PDF escaneados con Ollama en tu propio ordenador, con OpenAI o un servicio parecido, o con
  Azure. Cada una dice qué sale de tu ordenador y a dónde, la ventana principal enseña siempre lo
  que está activo, y Privado lo apaga todo de un clic. Las claves se guardan cifradas, solo para
  tu cuenta de Windows.
- **Instalación sin internet.** Cada versión trae ahora un paquete del motor de unos 95 MB. Ponlo
  junto a MdPipe.exe y el primer arranque se instala desde él en vez de descargar nada. Si pones
  también su `.sha256` al lado, un paquete que no coincida se rechaza.
- **Una instalación cortada ya no rompe MdPipe.** Si MdPipe se cerraba, o se apagaba el ordenador,
  mientras instalaba su motor, podía quedarse con un Python que no arrancaba, y cada inicio se
  atascaba detrás de un error de Windows por una DLL que faltaba. Ahora el motor se monta aparte y
  solo ocupa su sitio cuando funciona, los procesos de Python que lanza MdPipe terminan cuando
  termina él, y un Python que no arranca se detecta en segundos y se vuelve a instalar.
- **Una primera descarga más pequeña**, un tercio menos: las partes de MarkItDown que hablan con
  servicios en línea solo se descargan si activas alguna. Y una opción para no buscar
  actualizaciones nunca, para que MdPipe no se conecte por su cuenta en absoluto.
- **Los PDF largos se convierten por partes.** Un libro de varios cientos de páginas se convierte
  ahora de 100 en 100 páginas y se vuelve a unir en un solo `.md`, y la lista enseña por dónde va
  ("400 de 800 páginas"). Un PDF que tardaba más de cinco minutos fallaba por tiempo; ahora el
  límite cuenta por parte. En los libros de prueba el resultado es idéntico a convertirlos enteros.
- **MarkItDown 0.1.10.** Trae límites de tamaño pensados para servidores que reciben archivos de
  cualquiera, y con ellos un PDF de 400 páginas o un Word lleno de fotos dejarían de convertirse.
  MdPipe sube esos límites, porque los archivos son tuyos, y mantiene la protección contra bombas
  zip. Todo lo demás sale exactamente igual que con 0.1.9. El primer arranque después de
  actualizar reinstala el motor una vez.
- **Los CSV de Excel en español salen como tabla.** Ese Excel separa las columnas con punto y
  coma, MarkItDown solo entendía comas y cada fila acababa en una sola celda. MdPipe ahora detecta
  el separador. Los archivos de texto antiguos que no son UTF-8 también conservan las tildes: en
  un archivo corto, José Muñoz podía salir como José Muńoz.
- **Los números de Excel conservan todas sus cifras.** 1234567.89 salía como 1.234568e+06, sin
  los céntimos, y 3 como 3.000000e+00.
- **El audio sale como Omitido, en gris.** MdPipe no manda el audio a Google para transcribirlo,
  y un archivo que se deja fuera a propósito no es un error. El motivo aparece al pasar el ratón
  por encima, y ya no se ofrece convertirlo otra vez.
- **Trece idiomas, como prefieras.** Inglés, español, catalán, gallego, euskera, francés, alemán,
  italiano, portugués de Brasil, neerlandés, polaco, japonés y chino simplificado, en una lista
  abajo de la ventana, cada uno con su bandera y escrito en su propio idioma. MdPipe arranca en el
  más parecido al de Windows y recuerda el que elijas. Antes solo había español e inglés.
- **Novedades.** Un enlace abajo de la ventana enseña cada versión, su fecha y lo que cambió.
  Después de una actualización lleva un punto hasta que lo abres.
- **Correcciones de seguridad de las últimas actualizaciones de .NET.** El exe lleva su propia
  copia de .NET, así que las correcciones de Microsoft solo te llegan con un MdPipe nuevo.

## 0.9.1 - 2026-10-23

- **El audio ya no sale de tu ordenador.** MarkItDown transcribe el audio subiéndolo a Google, por
  HTTP sin cifrar, y no lo decía en ningún sitio. MdPipe ya no transcribe audio y, si lo intentas,
  te explica por qué.
- **Las imágenes y los PDF escaneados ya no salen como archivos "convertidos" vacíos.** MarkItDown
  no reconoce texto en imágenes, así que no devolvía nada y MdPipe lo guardaba con un tic verde.
  Ahora avisa de que no ha encontrado texto, no escribe nada y deja las imágenes y el audio fuera
  al escanear carpetas.
- **No se sobrescribe nada sin preguntar.** Si ya existe un `.md` con el mismo nombre, MdPipe
  pregunta si reemplazarlo o conservar los dos. Antes lo reemplazaba sin decir nada, y podían ser
  tus propias notas.
- **Mismo nombre, distinto archivo:** `informe.pdf` e `informe.docx` pasan a ser `informe.pdf.md`
  e `informe.docx.md` en vez de `informe.md` e `informe-2.md`.
- **MarkItDown 0.1.9**, que trae una lista de certificados actualizada tras un aviso de seguridad.
- **Python 3.14.9** para la copia que descarga MdPipe cuando no tienes Python propio. La anterior,
  3.12.7, iba dos años por detrás en parches de seguridad. Se reemplaza en el primer arranque, así
  que ese tarda un par de minutos.
- La zona para soltar archivos funciona con el teclado y con lectores de pantalla, Convertir solo
  aparece cuando hay algo que convertir, se guarda un pequeño log en `%APPDATA%\mdpipe` por si
  algo falla, y "1 archivo(s)" ya se lee como una frase normal.

## 0.9.0 - 2026-09-29

- **MarkItDown 0.1.8.** Unas cuarenta correcciones pequeñas del motor: CSV con BOM, tachado y
  subrayado en Word, gráficos en PowerPoint, mensajes de Outlook, ecuaciones y más. En los
  documentos de prueba el resultado es idéntico al de 0.1.7. El primer arranque después de
  actualizar reinstala el motor una vez, así que tarda un poco más de lo normal.
- **Python 3.14 funciona.** MarkItDown 0.1.7 no se podía instalar en él, así que MdPipe lo
  ignoraba y descargaba su propio Python. Si tienes 3.14, esa descarga ya no hace falta.

## 0.8.0 - 2026-09-16

- **Corregido: cualquier documento con una tilde en su ruta fallaba al convertirse.** No solo en
  el nombre del archivo, en toda la ruta, así que bastaba una cuenta de Windows llamada Muñoz o una
  carpeta llamada Año 2026 para que fallaran todos los archivos con un error de codificación.
  MdPipe le pasaba la ruta al motor con la codificación equivocada. Pasaba desde la primera versión.
- **Cuando la instalación falla, MdPipe avisa si hay una versión más nueva**, porque esa versión
  puede ser justo el arreglo. Antes no decía nada precisamente en la pantalla donde más importaba.
- Si tienes varios Python instalados, MdPipe elige uno que pueda usar en vez de coger siempre el
  más nuevo. Tener 3.14 junto a 3.12 hacía que se descargara un Python que ya tenías.
- Cancelar la primera instalación ya no deja a pip descargando en segundo plano.
- Abrir un enlace, o reiniciar después de una actualización, ya no puede cerrar la app si Windows
  se niega.
- En la herramienta de línea de comandos, el texto convertido con tildes se ve bien, y `convert`
  ya no depende del manifest en línea para decidir si tu motor sirve.

## 0.7.1 - 2026-09-16

- **Corregido: la primera instalación fallaba en equipos con Python 3.14.** MdPipe aceptaba
  cualquier Python del sistema a partir de 3.10 y montaba su entorno encima, pero las dependencias
  de MarkItDown todavía no llegan tan alto, así que la instalación moría a medias con un muro de
  mensajes de pip. El Python que trae MdPipe, que sí habría funcionado, se quedaba sin usar. Ahora
  MdPipe ignora un Python del sistema en el que no puede instalar y usa el suyo. A quien ya se
  hubiera quedado atascado se le arregla solo en el siguiente arranque.
- Si aun así la instalación falla con un Python del sistema, MdPipe lo reintenta con el suyo, lo
  que cubre también el próximo choque de versiones y no solo este.
- El mensaje cuando pasa eso dice lo que de verdad ha fallado. Antes sugería revisar el proxy, el
  cortafuegos y el antivirus, que era buscar en el sitio equivocado.

## 0.7.0 - 2026-09-03

Nada de esto cambia lo que hace MdPipe. Es la ronda que vino después de publicar una versión que
no abría, y va entera de que no vuelva a pasar.

- **Ya no se puede publicar una versión que no abre.** Al publicar, se arranca el ejecutable recién
  generado y se espera a que salga su ventana antes de adjuntar nada.
- **El motor de conversión tiene tests.** Tenía seis y los seis probaban una función que recorta
  texto; lo que pasaba si el worker moría a mitad de un lote se daba por bueno sin comprobarlo.
  Ahora lo cubren doce, con un worker que falla a propósito cuando se le pide.
- **El gestor del entorno tiene tests**, por primera vez. Es el fichero del que han salido todos los
  fallos que han llegado desde otros ordenadores.
- **Una lectura de formatos rota ya no pasa por una lista vacía.** MarkItDown no ofrece una forma
  oficial de listar lo que lee, así que MdPipe usa un detalle interno que cualquier versión puede
  cambiar. Antes ese fallo era silencioso y cambiaba una lista buena por una vacía; ahora se avisa
  y se conserva la lista que ya había.
- Los tests de las ventanas detectan un binding que no se resuelve, no solo uno que lanza un error.

## 0.6.1 - 2026-08-24

- **Arregla la 0.6.0, que no abría.** La ventana no se llegaba a construir y la app enseñaba un
  error en vez de arrancar. Un binding de la barra de actualización era de doble sentido sobre una
  propiedad de solo lectura, y WPF lo rechaza justo al dibujar la ventana. La 0.6.0 no tenía nada
  más mal, pero tampoco importaba.
- Ahora los tests construyen y dibujan las ventanas, así que una versión que no abre no puede
  volver a salir.

## 0.6.0 - 2026-08-24

- **MdPipe se puede actualizar solo, si le dices que sí.** El aviso ahora se encarga de todo:
  descarga la versión nueva, la comprueba con el checksum publicado, se reemplaza y se reinicia.
  Pregunta antes, siempre, y si no puede escribir en su propia carpeta abre la página de la versión
  en vez de quedarse a medias.
- **El motor ya no cambia por su cuenta.** Cada versión de MdPipe instala exactamente la versión de
  MarkItDown con la que se probó, que va dentro del ejecutable en vez de descargarse del
  repositorio. Un motor nuevo llega cuando llega un MdPipe nuevo. Instalarlo además ya no depende
  de poder conectar con GitHub.

## 0.5.0 - 2026-08-24

- **Soltar una carpeta ya no congela la ventana.** El escaneo recorría todo el árbol en el hilo de
  la interfaz: `Documentos` tardaba 4,6 segundos en el ordenador donde se midió, una carpeta de
  proyectos 12,5, y todo ese rato la ventana decía "No responde". Ahora va en segundo plano, enseña
  cuántos archivos lleva encontrados y se puede parar, quedándose con lo que ya había recogido.
- **Los archivos que sueltas durante la primera instalación ya no se pierden.** El primer arranque
  pasa minutos descargando Python, y lo que soltaras mientras tanto desaparecía sin más.
- **Una red lenta ya no puede romper una instalación que funciona.** Un proxy que aceptaba la
  conexión y luego no respondía dejaba a MdPipe con "La instalación falló" en equipos donde el
  motor estaba instalado y funcionando, porque un tiempo de espera agotado se notifica distinto que
  una petición fallida y el plan sin conexión nunca llegaba a usarse.
- **La app abre unas dos veces y media más rápido.** Arrancaba tres intérpretes de Python en cada
  inicio para no enterarse de nada nuevo. Medido de principio a fin: de 1199 ms a 442 ms.
- **MdPipe avisa cuando hay un MdPipe más nuevo.** El ejecutable portable no tenía forma de
  saberlo, así que la gente se quedaba en versiones viejas con fallos ya arreglados. No se descarga
  ni se reemplaza nada solo; hay una barra con un enlace que se puede cerrar, y una línea en
  `mdpipe status`.
- Una tarea semanal vigila PyPI por si sale una versión nueva de MarkItDown, convierte documentos
  de muestra con la nueva y con la validada, y abre un issue con las diferencias.

## 0.4.0 - 2026-08-21

- Los lotes van de tres a ocho veces más rápido: un solo proceso del motor atiende todo el lote en
  vez de pagar dos segundos de arranque por archivo. Cinco archivos pasaron de 13,8 s a 4, y veinte
  de unos 55 s a 6,5.
- Un botón "¿Qué puede convertir?", con los formatos que lee el motor instalado en ese ordenador en
  vez de una lista escrita a mano. La de a mano ya se había quedado desfasada.
- El modo "Probar todos los archivos", que deja al motor decidir por el contenido cuando un archivo
  tiene la extensión mal o no la tiene.
- La interfaz sigue el idioma de Windows: español en un Windows en español, inglés en todos los
  demás.
- Los archivos que sueltas sobre `MdPipe.exe`, o que le mandas con "Abrir con", se recogen. Antes no
  pasaba nada.
- Un tiempo máximo por archivo, para que un documento problemático no pueda dejar colgada una
  conversión para siempre.

## 0.3.0 - 2026-08-20

- La línea de comandos acepta varias entradas a la vez: archivos, carpetas y patrones, con
  `--recursive`.
- Un archivo que falla ya no para los demás, y el código de salida le dice a un script si todo ha
  ido bien.
- Corregido: convertir un árbol de carpetas en una sola carpeta de salida sobrescribía sin avisar
  los archivos con el mismo nombre, así que `2025\informe.pdf` y `2026\informe.pdf` acababan los
  dos en `informe.md`. También pasaba en la app de escritorio.

## 0.2.0 - 2026-08-05

- Progreso real durante la descarga de la primera instalación, y un botón Cancelar para las
  conversiones.
- Se pueden soltar carpetas enteras en la ventana, con sus subcarpetas.
- La carpeta de salida se recuerda entre sesiones.
- Corregido: el proxy del sistema se detectaba pero nunca se le pasaba al descargador.
- Corregido: reinstalar fallaba sin avisar con archivos de solo lectura.

## 0.1.2 - 2026-07-01

- Corregido: en un equipo con un Python muy antiguo, MdPipe montaba el entorno encima y la
  instalación fallaba con un confuso "no matching distribution found". Ahora un Python del sistema
  anterior a 3.10 se ignora y se usa el que trae MdPipe.

## 0.1.1 - 2026-07-01

- Corregido: la primera instalación fallaba detrás de un proxy corporativo, porque pip no coge solo
  el proxy de Windows.
- Cuando la instalación falla, ahora dice lo que de verdad ha fallado en vez de echarle la culpa a
  la conexión.

## 0.1.0 - 2026-07-01

Primera versión. Un ejecutable portable para Windows y una herramienta de línea de comandos que
convierten documentos a Markdown con Microsoft MarkItDown, sin instalador y sin necesitar .NET ni
Python.
