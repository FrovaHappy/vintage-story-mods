# Seraph Atlas

Prototipo de mapa y minimapa para Vintage Story 1.22.7. El perfil SP aislado de Debug permite importar el mapa vanilla con confirmación y respaldo verificado al volver a entrar. La compilación Release conserva el mapa vanilla. La activación pública sigue bloqueada hasta comprobar el aislamiento del guardado.

- [ODD y etapas de implementación](../../odd/seraph-atlas.md)
- [Resultados y protocolo de diagnóstico](docs/validation.md)
- [Registro de rendimiento y almacenamiento por tarea](docs/performance.md)
- [Decisiones e historial del plan](docs/plan.md)
- [Viabilidad técnica, arquitectura y optimizaciones](docs/feasibility.md)

Los mapas nuevos y las importaciones nuevas usan **LZ4**. Las bases anteriores conservan su formato. En `Ctrl+Alt+O → Seraph Atlas → Cliente → Diagnóstico` puedes activar el registro. Los perfiles de desarrollo lo fuerzan con `VSMODS_DEV_MODE=1`. El perfil «All Mods» permite probar la configuración conjunta; para probar el terreno sigue usando [SP aislado](docs/validation.md#depuración).

`src/` contiene la capa de terreno, el almacén incremental y las pruebas de concepto de conversión y marcadores. Las [maquetas](docs/ui/README.md) siguen siendo propuestas. El prototipo conserva los controles y la sincronización de marcadores del juego. No requiere FastMap ni Terrain Sampler.
