# Task: Diagnóstico por lado y consolidación de SystemUI vanilla

- **Estado:** `completed`
- **Origen:** petición del usuario de resolver la deuda de `to-migration.md` y mantener el soporte vanilla. Extracción compartida confirmada.
- **Objetivo y alcance:** resolver §§1–3 en los dos mods y sus módulos embebidos; conservar el comportamiento de juego y la estética vanilla.
- **Archivos clave:** `modules/utils/src/{Debug,Compatibility}`, `modules/ui/{UI.csproj,src/Theme}`, `modules/setting/src/UI`, `mods/{seraph-qol,comerciantes}/src` (ModSystem, Patches, renderers, diálogos, configuración), `tests`, `scripts/package-mods.ps1`.

## Decisiones cerradas

- Un `ModDebug` por instancia/lado, configuración vigente o `VSMODS_DEV_MODE=1` al arrancar; `SERAPHQOL_DEV_MODE=1` se admite para Seraph QoL. Diagnóstico en el log, sin eco de chat ni comandos.
- `SystemUI` identifica módulo y namespace. Se compila por fuente; no hay dependencia de ImGui. `seraphui` solo identifica al mod obsoleto: advertir por mod y lado sin modificar archivos.
- Reutilizar `SystemUITheme` y métricas por función, conservando colores y dimensiones. Acotar los puentes estáticos necesarios para Harmony y aislar accesos opcionales a miembros privados con fallback vanilla.
- Compartir por fuente en `modules/ui` la búsqueda de controles sin clave del compositor de Vintage Story (confirmado). Usar primero la clave pública del mapa.
- TDD para lógica pura; compilación y comprobación manual en juego para Harmony, Cairo y composición. No se rediseña el sistema de eventos de ítems.

## Checklist

- [x] Probar e implementar el logger de instancia y su política de activación.
- [x] Conectar consumidores de ambos lados y actualizar mensajes, opciones y traducciones.
- [x] Unificar nombre, revisar guard y verificar el contrato de paquetes vanilla.
- [x] Centralizar tema de controles, inventario y métricas de diálogos.
- [x] Migrar tipografías HUD, tarjetas y paleta de indicadores.
- [x] Acotar puentes Harmony por lado y calcular la posición del HUD desde la configuración viva.
- [x] Aislar reflexión residual y revisar rutas de fallback.
- [x] Actualizar inventario, roadmap, publicación y changelogs.
- [x] Verificar solución, empaquetado y dependencias de los dos ZIP.

## Comprobaciones manuales pendientes en partida

Abrir ajustes con Ctrl+Alt+O en SP/MP, guardar debug por lado y comprobar logs y chat. Verificar inventario, handbook, historial, indicadores, menús radiales, brújula y HUD vanilla a dos escalas; abrir comercio y bajo horno, reconectar y repetir. Comprobar que el marcador de un proyectil sobrevive al cierre del mapa y desaparece al recogerlo. Con `seraphui` instalado comprobar el aviso de cada mod.
