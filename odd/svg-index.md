# Catálogo SVG compartido

**Alcance:** `modules/ui/svg`, compilación de los mods y Settings. Mantener los dominios, las rutas públicas y los créditos de Atlas. Seleccionar por proyecto durante el build sin instalar dependencias ni recorrer el disco durante el juego.

- [x] Probar aislamiento de dominios, referencias estáticas, traducciones, duplicados y recursos sin uso.
- [x] Mover los 230 SVG sin alterar su contenido y enlazar cada selección desde MSBuild. Conservar el conjunto dinámico del selector de Atlas.
- [x] Verificar los archivos emitidos por mod, tests y Release. Rutas y contenido idénticos: Comerciantes 6, Atlas 214, QoL 14 y Diagnósticos 2. Los dos iconos compartidos se conservan por dominio para permitir instalaciones independientes.
