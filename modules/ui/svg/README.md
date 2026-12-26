# Catálogo de SVG

Cada archivo se guarda aquí una vez, con su ruta relativa a `textures/`. `SvgIndex.targets` lee el código incluido en `Compile` y los JSON en `Content` de cada proyecto con `SettingAssetDomain`. Deduplica las rutas y enlaza únicamente los SVG seleccionados en `assets/<dominio>/textures/`. Una referencia local ausente falla al compilar.

Para usar un SVG desde C#, escribe la ruta literal `"textures/icons/map.svg"` o `"seraphqol:textures/icons/map.svg"`. En `UiRichTextBuilder.Text` o en una traducción para QoL, `<<svg:seraphqol:map>>` selecciona ese mismo archivo. El dominio debe coincidir con el proyecto que lo empaqueta. `<<icon:seraphqol:icons/map.svg>>` también funciona.

El índice es léxico: las referencias literales en comentarios también cuentan. Para rutas calculadas declara `<SvgUse Include="icons/map.svg" />` en un `ItemGroup`. Atlas incluye `icons/worldmap/` porque el selector descubre todos sus iconos. Consulta `mods/seraph-atlas/WAYPOINT-ICONS.txt` para los créditos y las condiciones del paquete de terceros.

`Texto <<icon:gear>> <<icon:check>> <<item:game:gear-rusty>> <<block:game:rock-granite>>` usa recursos del juego. Los códigos de objetos y bloques admiten dominios de mods. `Literal` muestra el texto sin procesar. Los controles de texto plano no interpretan etiquetas.

Prueba de aislamiento: `dotnet msbuild tests/SvgIndex/Index.proj`. Para inspeccionar un mod: `dotnet msbuild mods/seraph-atlas/SeraphAtlas.csproj -t:IndexModSvg -getItem:_SelectedSvg`.
