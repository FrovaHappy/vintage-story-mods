# Task: Economía regional dinámica y dificultad configurable

- **Origen:** `mods/comerciantes` (`tradersoverhaul`)
- **Estado:** `in-progress`
- **Archivos clave:** `mods/comerciantes/src/{Economy,Config,Network,Directory,Client,Inventory}/`, `mods/comerciantes/src/ComerciantesModSystem.cs`, `mods/comerciantes/assets/tradersoverhaul/{config,lang}/`, `tests/Comerciantes.Tests/{Pricing,Saturation,Trading,Config}/`, `mods/comerciantes/balance.md`.

## Objetivo y alcance

Permitir ajustar por mundo cuánto cuesta comprar, cuánto se gana al vender y cuánto comercio sostiene el mercado. Premiar producción, almacenamiento y transporte físico. Garantizar que el beneficio por escasez se agote sin reposición. Compartir necesidades entre jugadores de la misma zona, preservar partidas existentes e integrar bienes de terceros por datos.

Incluye compra, venta, trueque con saldo neto, directorio, comercio instantáneo, persistencia, UI, simulador y migración. Mantener engranajes enteros, inventario físico de ofertas y ciclos de reposición del juego. Las reservas virtuales representan necesidades; no crean artículos físicos. La integración específica con cada mod se distribuye por separado.

## Checklist

Cada bloque se divide en cambios de hasta unas 400 líneas. Antes de implementar cada contrato, escribir las pruebas correspondientes de la matriz y comprobar que detectan el comportamiento que se quiere corregir. Marcar cada punto al completarlo.

### 1. Contratos y pruebas de referencia

- [x] 1.1 Definir en `Economy/` modelos puros de producto, familia, condición, mercado, reloj, posición con dimensión, procedencia del valor, perfil efectivo y revisión. Adaptar el estado del juego en los límites del dominio.
- [x] 1.2 Definir una operación determinista que recibe una instantánea y un carrito y devuelve cantidades, remanentes, desglose, motivos de rechazo y cambios de estado sin mutar el mundo. Usar la misma operación al consultar y confirmar.
- [x] 1.3 Crear fixtures de los nueve arquetipos, mercancías de todos los niveles, mercados vecinos/lejanos, dos jugadores y mundos guardados de la versión anterior. Registrar una referencia reproducible antes del cambio.
- [x] 1.4 Incorporar pruebas parametrizadas de la matriz, reloj y semillas controlados, generador de carritos y comprobaciones de conservación tras cada operación.

### 2. Precios, lotes y liquidación

- [x] 2.A Regresión de topes: rechazar antes de consumir el lote que rebasa unidades o volumen, aplicar multiplicador antes del redondeo y usar el menor precio efectivo por unidad del mismo código local o del directorio. Quedan en 2.4 las equivalencias, presupuesto y capacidad.

- [x] 2.1 Centralizar en `PriceCalculator` la valoración marginal de ambos sentidos. Separar precio de referencia, margen, cálculo de lotes y liquidación. Reutilizar `TradeCartPlanner` para consolidar líneas y validar existencias.
- [x] 2.2 Agrupar los cinco espacios por identidad económica equivalente. Permitir lotes mayores que una pila, incluir cantidades de lotes físicos de compra y devolver sobrantes. Seleccionar cantidades en orden determinista, conservando atributos y procedencia de cada pila.
- [x] 2.3 Liquidación híbrida: agrupar primero los lotes equivalentes. Exigir al menos un engranaje liquidable antes de consumir y conservar solo el residuo de una liquidación efectiva. Usar precisión fija, límites comprobados y residuos persistentes ligados a jugador, comerciante, producto y sentido. No transferir créditos entre mercados. Mostrar el saldo fraccionario y conservarlo entre sesiones.
- [x] 2.4 Aplicar margen sobre el precio efectivo más barato por unidad equivalente, incluidos descuentos, tamaño de oferta y redondeo. Cuando el techo no permita pagar un engranaje, ampliar lote o rechazar sin consumir. Verificar presupuesto y capacidad antes de aceptar cada incremento.
- [x] 2.5 Validar el plan completo en el servidor, incluidas cantidades, condición, fondos netos, entrega, distancia, vigencia y revisiones. Confirmar una vez o revertir todos los cambios. Ante diferencias enviar nueva cotización y requerir confirmación.

### 3. Configuración

- [x] 3.1 Integrar perfiles y parámetros de la tabla en `ComerciantesConfig`, `ComerciantesSettingsProvider` y `ComerciantesSettingsSystem` mediante `SettingDescriptor`. Separar opciones económicas del servidor de preferencias visuales locales.
- [x] 3.2 Resolver valores globales y por mundo. Seleccionar perfil copia parámetros económicos; editar uno activa `Custom` conservando el resto. Restablecer perfil no borra excepciones de productos, permisos, directorio ni mercados.
- [x] 3.3 Validar rangos, valores finitos, porcentajes, combinaciones y desbordamientos. Aplicar cambios como una revisión indivisible, invalidar cotizaciones y sincronizar clientes. Conservar última configuración válida ante errores.

### 4. Mercado y transporte

- [x] 4.A Desactivar el máximo predeterminado de dos unidades en configuraciones nuevas y separar el límite local del volumen global explícito. La migración de valores guardados queda en 6.1.

- [x] 4.1 Evolucionar `WorldSaturationRegistry` a reservas por comerciante y familia. Definir objetivos, consumo, especialidad y presupuesto por arquetipo en JSON. Sustituir el máximo general de dos unidades por capacidad; conservar límites explícitos del administrador.
- [x] 4.2 Implementar recuperación bajo demanda, difusión regional por distancia y dimensión, estacionalidad por clima y necesidades derivadas de las ofertas solicitadas. Retirar el bono aleatorio acumulable. Proyectar tendencias para el directorio.
- [x] 4.2.1 Validar en SP un mercado aislado sin compras de otros jugadores. Implementar consumo autónomo, recuperación de liquidez y estimaciones de próxima venta según las reglas de SP.
- [x] 4.3 Integrar dinero efectivo del comerciante, capital objetivo y reposición por ciclo. Contabilizar ventas, compras y reposición una sola vez incluso con el comerciante descargado. Evitar doble reposición al cargarlo.
- [x] 4.4 Integrar transporte remoto en `KnownTradersRegistry` y ambos diálogos. Respetar `EnableInstantTrade`, `DirectorySyncMode` y `MaxPhysicalTradeDistance`. Usar un único registro económico por entidad para todos los jugadores.
- [x] 4.5 Añadir pedidos temporales y eventos regionales configurables con cantidad, vigencia y presupuesto compartidos. Agotar o expirar sin renovar al reabrir el diálogo. Aplicar las mismas reglas de margen y stock.
- [x] 4.6 Implementar aceptación por oficio y utilidad general, precios dinámicos en ambos sentidos y reventa física parcial. Persistir las ofertas de segunda mano y sincronizarlas con el directorio.
- [x] 4.7 Implementar `TraderProsperity` con cierre de ciclos, progresión compartida, configuración y pruebas. Mostrar nivel, avance confirmado, aportes pendientes, próximo cierre y beneficios en diálogo y directorio.
- [x] 4.7.1 Configurar `PreserveProsperityOnInactivity` en servidor, activo por defecto. Al desactivarlo restar un punto por ciclo completo sin transacciones, hasta cero. Aplicar cambios desde el siguiente ciclo, sin penalizaciones retroactivas.
- [x] 4.7.2 Persistir ciclos por entidad, compensar flujos de la misma familia dentro del ciclo y aplicar el multiplicador de capacidad a la curva de saturación.
- [x] 4.7.3 Integrar consumo efectivo, compensación entre ciclos, capital objetivo, parámetros de progresión e interfaz con las reservas de 4.1–4.3.
- [x] 4.8 Exponer y probar el plazo máximo de recuperación de demanda para SP y MP, con ajustes por familia.

### 5. Compatibilidad por datos

- [x] 5.A Retirar pagos genéricos por objetos desconocidos, impedir que las reglas de nombres vanilla asignen valor a otros dominios y descartar ingredientes sin resolver.

- [x] 5.1 Ampliar `ItemValuationRegistry`, `TraderAffinityMatrix`, `SaturationGroupRegistry` y `SaturationCapRegistry`. Cargar definiciones por dominio, validar referencias y emitir diagnósticos de reglas ganadoras, conflictos y exclusiones.
- [x] 5.2 Resolver recetas verificables, conversiones, sustitutos y familias según las reglas de valoración. Separar adaptadores de procesos del motor de coste. Publicar ejemplos de integración sin dependencia de un mod externo.
- [x] 5.3 Recalcular índices al cambiar definiciones. Preservar estado huérfano de mods retirados con identificadores estables y reconciliarlo al reinstalar. Impedir que añadir variantes multiplique el presupuesto de una familia.

### 6. Persistencia, red e interfaz

- [x] 6.1 Implementar esquema versionado, migración automática y recuperación según el protocolo inferior. Probar partidas nuevas, antiguas, interrumpidas y multijugador.
- [x] 6.2 Extender `Network/TraderPackets.cs` sin reutilizar etiquetas ProtoBuf. Versionar capacidades, revisión, identificador de operación y desglose. Rechazar confirmaciones incompatibles con mensaje localizado.
- [x] 6.3 En `GuiDialogCustomTrader`, `GuiDialogTraderDirectory` y tooltips mostrar precio por lote, cantidad aceptada/restante, causa del límite, tendencia, antigüedad, transporte, fracciones y saldo final. Distinguir estimación histórica, valor base y oferta confirmable.
- [x] 6.4 Localizar textos y ajustes en `en`, `es-es`, `es-419`, `ru`. Cubrir claves y marcadores en `LocalizationTests.cs`.
- [ ] 6.5 Verificación manual en SP/MP: comprobar render, escalas, textos largos, actualización y confirmaciones simultáneas, recuperación, migración y restauración en copias de prueba. Renovar las cuatro capturas y registrar el resultado según `mods/comerciantes/publisher/screenshots/README.md` antes de cerrar.

### 7. Calibración y entrega

- [x] 7.1 Ejecutar matriz y simulador. Publicar entradas, semillas, resultados por perfil y valores definitivos en `balance.md`. Toda corrección de una secuencia fallida añade una regresión mínima.
- [x] 7.2 Documentar ajustes, migración, restauración, transporte e integración de mods. Actualizar `publisher/description.html`, `publisher/metadata.md`, la guía de capturas y `changelogs/unreleased.md` en inglés. Recomendar versión según compatibilidad. Las capturas en juego se verifican en 6.5.
- [x] 7.3 Verificar Zero Dead Code, retirar rutas de cálculo duplicadas y mantener lectores necesarios para migrar. Ejecutar `dotnet test VintageStoryMods.sln --no-restore -m:1` y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` tras la última edición. Registrar los resultados automatizados en la entrega.

## Notas: reglas de aceptación

### Perfiles de partida

Valores iniciales de simulación. `Normal` es el predeterminado en mundos nuevos. Compra y venta se expresan desde la perspectiva del jugador.

| Perfil | Compra | Venta | Capital | Capacidad | Recuperación | Margen mínimo | Influencia cercana | Durabilidad mínima |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| VeryEasy | 0.75 | 1.35 | 2 | 2 | 2 | 10% | 10% | 30% |
| Easy | 0.90 | 1.15 | 1.5 | 1.5 | 1.5 | 15% | 20% | 40% |
| Normal | 1 | 1 | 1 | 1 | 1 | 25% | 35% | 50% |
| Hard | 1.20 | 0.80 | 0.80 | 0.75 | 0.75 | 35% | 50% | 65% |
| Extreme | 1.50 | 0.60 | 0.60 | 0.50 | 0.50 | 45% | 65% | 80% |

Exponer también radio (1500 bloques), intensidad estacional, tarifas de transporte, topes por familia, política de desconocidos y activación de pedidos/eventos. Los perfiles respetan siempre conservación, margen local y capacidad. Cambiar dificultad no genera existencias, dinero ni crédito retroactivo.

### Formación de precios y reservas

1. Normalizar el valor por unidad física y la condición. Usar oferta física para el precio minorista y valor intrínseco para adquisición. Aplicar especialidad, necesidad, región, temporada, condición y dificultad una vez. Los bienes sin durabilidad no reciben penalización por desgaste. Excluir mercancía caducada o sin identidad verificable.
2. Expresar reservas en unidades equivalentes de familia con conversiones fijas independientes del precio y de la dificultad. El objetivo cero indica desinterés. En estado inicial neutral usar reserva igual al objetivo. Las ventas del jugador añaden reservas; las compras retiran hasta cero. El stock físico limita siempre la entrega.
3. Interpolar linealmente la necesidad entre estos puntos `(reserva/objetivo, factor)`: `(0,1.60)`, `(0.25,1.35)`, `(0.5,1.20)`, `(1,1)`, `(1.5,0.70)`, `(2,0.40)`, `(3,0.15)`, `(4,0)`. A partir de cuatro objetivos no adquirir más. Ajustar ambos precios con la escasez. Integrar por tramos para que dividir la venta no mejore el retorno.
4. Recuperar hacia el objetivo sin sobrepasarlo: reducir la desviación por `objetivo × tasa diaria × días × recuperación`. Usar días de juego fraccionarios y tasas iniciales de 30% alimentos, 20% combustible, 15% materias primas, 10% textiles, 7% herramientas, 5% armas, 3% muebles, 2% joyas y 1% reliquias. Actualizar con los parámetros anteriores antes de cambiarlos.
5. Propagar desviaciones locales originales con peso `influencia × max(0, 1 − distancia/radio)` a vecinos de la misma dimensión. Radio cero desactiva difusión. Acotar el agregado, excluir la propia entidad y evitar retransmisión. Sin bloqueo mundial por defecto. Indexar por zona y podar desviaciones recuperadas.
6. Aplicar temporadas locales con tabla por familia: semillas en siembra, grano barato en cosecha, abrigo, leña y conservas en invierno. Usar factor neutro sin clima conocido. Limitar el efecto conjunto de temporada, pedidos y eventos con un máximo explícito por familia.
7. Limitar el pago al menor entre valoración marginal, presupuesto de familia, fondos y precio efectivo local de adquisición del jugador multiplicado por `1 − margen`. Considerar ofertas equivalentes de la zona, incluida la última oferta agotada durante el ciclo. Sin oferta comparable usar referencia minorista de familia. Validar el ciclo completo de compra y devolución con el cambio de reservas incluido.
8. Dentro de una operación, calcular compras y ventas desde la misma revisión. No usar una línea para crear una prima cobrable en otra. Reservar oferta, fondos netos y espacio de entrega antes de liquidar. El vendedor recibe el coste de mercancías; el transporte se descuenta aparte y no aumenta la billetera del comerciante.

### Especialización, producción y precios

- Clasificar por datos cada familia como especialidad, complemento, utilidad general o ajena al oficio. Aceptar las tres primeras con su afinidad si existe demanda; rechazar la última con motivo específico. Una petición activa habilita su producto hasta cubrir la cantidad solicitada. En arquetipos desconocidos permitir solo utilidad general verificada. Probar que cada oficio tiene al menos dos familias asequibles en SP.
- Usar los mismos límites para producción manual e industrial. La capacidad depende del mercado, familia y prosperidad. Repartir entre jugadores, variantes, máquinas o espacios no crea demanda adicional. La capacidad de reventa física es independiente del volumen que el comerciante acepta adquirir.
- Tanto la oferta física original como la de segunda mano responden a la escasez. Conservar como ancla el precio original por unidad o la referencia minorista verificada. Aplicar al ancla el factor de mercado local, regional y estacional combinado, acotado inicialmente a `[0.60, 1.60]`, y después condición y dificultad. Nunca usar la última cotización como nueva ancla. En adquisición aplicar la curva completa hasta cero y el margen final. Al agotarse una oferta, conservar su ancla para la siguiente reposición del mismo ciclo. Cotizar también la oferta de reventa que generaría la operación al comprobar el margen.

### Reventa física parcial

- Reservar un escaparate separado de las ofertas originales: inicialmente cuatro pilas por comerciante, vigencia de un ciclo desde la adquisición. Admitir solo productos útiles para su oficio o de uso general, con identidad, atributos y conservación reproducibles. Excluir perecederos sin simulación fiable, contenedores con contenido y objetos vinculados. El resto del comercio válido sigue la vía virtual.
- Apartar una de cada cuatro unidades elegibles por familia mediante un acumulador entero. Conservar solo el resto módulo cuatro; para bienes no apilables iniciar el contador en tres una sola vez por familia para admitir la primera pieza. Compartir contador entre jugadores y operaciones. Sin espacio disponible, derivar esa parte al consumo virtual sin reservar derechos futuros.
- Transferir las piezas reales al escaparate dentro de la misma liquidación. Preservar estado, desgaste, atributos, identidad de oferta y vencimiento. Permitir compra por cualquier jugador, incluido el vendedor, con margen y precio vigentes. No fusionar partidas con vencimientos diferentes. No prolongar la vigencia al consultar, guardar o reponer ofertas originales.
- La adquisición aumenta la reserva una sola vez por el total. La reserva es un indicador de necesidad independiente del stock físico. Al revender descontar una vez las unidades equivalentes hasta cero. Al vencer retirar solo la oferta física: la recuperación autónoma ya representa consumo. Si falta un mod, suspender la oferta y conservar sus datos hasta reconciliar o vencer.

### Prosperidad compartida del comerciante

El desarrollo pertenece a la entidad y beneficia a todos los jugadores. Un único jugador puede completar la progresión vendiendo productos variados. La reputación personal queda fuera de esta entrega.

| Nivel | Puntos acumulados | Capital objetivo | Capacidad y presupuesto de familia |
|---|---:|---:|---:|
| Inicial | 0 | ×1.00 | ×1.00 |
| Establecido | 6 | ×1.25 | ×1.15 |
| Próspero | 18 | ×1.50 | ×1.30 |
| Consolidado | 36 | ×2.00 | ×1.50 |

1. **Medición.** Usar ciclos económicos completos de siete días de calendario por defecto, independientes de visitas y refrescos físicos. Anclar el primero al alta o migración. Fijar al inicio del ciclo el capital base del arquetipo antes de dificultad y prosperidad (`B > 0`) y las equivalencias de familia. Guardar identificador, fecha de cierre, referencias, flujos, puntos y última liquidación por entidad.
2. **Actividad neta.** Registrar únicamente entregas confirmadas de jugadores que cubran necesidad hasta el objetivo o pedidos activos, más las compras de ofertas originales. Para que un mercado inicialmente neutro pueda progresar solo con ventas, incluir también el excedente que absorba el consumo autónomo, atribuido al ciclo en que se absorbe. Llevar pendientes de suministro por familia; una retirada cancela primero esos pendientes. Excluir del progreso reventa de segunda mano, tarifas, residuos, regalos, reposiciones y ajustes administrativos. Descontar devoluciones y compras de vuelta, sin contabilizar dos veces una retirada. Las transformaciones reversibles comparten familia.
3. **Puntuación.** Por familia, compensar entradas y salidas opuestas en unidades equivalentes, valorar el flujo neto absoluto a referencia fija y limitar su aporte a `0.10 × B`. Una familia aporta un punto si alcanza ese umbral. Exigir al menos dos familias distintas en el ciclo; otorgar dos o tres puntos según familias válidas, máximo tres entre todos los jugadores. No trasladar sobrantes puntuados. El volumen aún pendiente de consumo mantiene su identidad entre ciclos. Para evitar puntuar una compraventa entre ciclos, registrar las salidas originales como saldo a compensar con futuras entregas equivalentes antes de acreditar suministro. Una salida ya aplicada a cancelar pendientes no suma puntos de venta. Las piezas expuestas para reventa no cuentan como suministro absorbido mientras sigan en el escaparate; al vencer pasan a pendientes, al venderse se descartan del cómputo.
4. **Ejemplo.** Con `B = 40`, cada familia necesita 4 GEV netos. Entregar 40 GEV de grano por sí solo da cero puntos. Si el consumo efectivo alcanza 4 GEV de grano y 4 de combustible se obtienen dos; con una tercera familia válida, tres. Al máximo ritmo se asciende tras 2, 6 y 12 ciclos acumulados (14, 42 y 84 días). Con dos familias constantes se alcanza el máximo en 18 ciclos. La conservación por inactividad está activada por defecto.
5. **Cierre.** Liquidar primero el tiempo transcurrido con las reglas anteriores, cerrar cada período una sola vez y aplicar el nivel al siguiente. Una operación en el instante de cierre pertenece al siguiente período. Procesar saltos de tiempo hasta agotar pendientes; omitir ciclos vacíos en bloque. Ningún saldo previo a la migración genera puntos. Una entidad nueva empieza en cero; descargar, mover o renombrar la misma entidad conserva el avance.
6. **Ascenso.** Multiplicar los objetivos base por dificultad y nivel una sola vez. Mantener dinero real, ofertas, residuos y desviación absoluta respecto al objetivo de reservas; conservar presupuesto gastado. El capital adicional se obtiene mediante la recuperación ordinaria. No otorgar descuentos, generar mercancía ni alterar límites explícitos. Invalidar cotizaciones al ascender.
7. **Ajustes.** Exponer `ProsperityEnabled`, duración de ciclo, umbrales, aporte mínimo, familias requeridas, máximo por ciclo y multiplicadores por nivel. Validar niveles ordenados, topes alcanzables y valores positivos. Aplicar cambios de puntuación al ciclo siguiente. Al desactivar, congelar puntos, cerrar sin premio el período parcial y aplicar multiplicadores neutrales. Al reactivar iniciar período nuevo sin acreditar el intervalo desactivado.

### Supervivencia en solitario (SP) y recuperación autónoma

- El caso base es un jugador con un solo comerciante accesible. El consumo local absorbe excedentes y la producción local cubre faltantes aunque nadie compre, el jugador no viaje y el comerciante esté descargado. Aplicar la misma regla en MP sin multiplicar la recuperación por jugadores conectados, visitas o conexiones.
- Usar exclusivamente días del calendario del mundo. Dormir o acelerar el calendario cuenta por el tiempo de juego avanzado. Pausar con calendario detenido, cerrar el mundo y esperar tiempo real aporta cero. Guardar el instante liquidado por mercado; si el reloj retrocede mantener esa marca hasta alcanzarla. Proyectar al consultar y consolidar antes de modificar. Consultar o guardar repetidamente no pierde fracciones ni reinicia el plazo.
- **Demanda:** aplicar la regla 4 de reservas de forma continua, sin esperar al refresco de ofertas. Recuperar solo la desviación pendiente. Cada venta añade su propio volumen al estado ya recuperado. Una familia saturada no bloquea otras con presupuesto disponible. El presupuesto de familia consumido se libera en proporción al volumen absorbido, sin superar su máximo.
- **Plazo máximo configurable:** `MaxDemandRecoveryDays` por mundo y familia, con `0` para conservar las tasas originales. Para un plazo positivo `D`, al variar externamente la desviación fijar ritmo diario como el mayor entre el ordinario y `desviación absoluta / D`. Persistir el ritmo hasta el equilibrio o una nueva operación que cambie esa reserva. No recalcularlo en consultas, cargas ni ventas de otras familias. Con 60 unidades excedentes, objetivo 100, tasa del 1% y `D = 30`, absorber dos unidades diarias. Este límite no repone caja, pedidos ni stock físico.
- **Dinero:** recuperar el déficit de capital mediante actividad local simulada, incluso si el jugador solo vende. Ritmo inicial: `capital objetivo × multiplicador de recuperación / duración del ciclo en días` por día de juego, limitado al déficit. Conservar fracciones sin poder gastar más que el saldo entero. Las compras del jugador aportan dinero inmediatamente; conservar excedentes ganados sin generar reposición adicional ni acumular tiempo de crédito. Registrar la emisión. Esta recuperación sustituye el abono periódico de dinero para el mismo período; el refresco físico solo renueva ofertas. Conciliar también al descargar y recargar la entidad.
- **Disponibilidad:** para la siguiente venta exigir simultáneamente demanda, capacidad del lote, presupuesto y dinero suficientes al precio proyectado. Mostrar el bloqueo dominante y el primer momento estimado para un lote, separado del retorno al precio normal y del refresco físico. Recalcular si cambia el mercado; si requiere nueva oferta, cambios externos o el lote nunca cabe, explicar el motivo sin prometer una fecha. La vista histórica conserva la fecha de referencia.
- **Ejemplo de control en Normal:** objetivo de 100 equivalentes de alimento, reserva 160 y consumo de 30 por día. Tras dormir medio día quedan 145; al día, 130; a los dos días, 100. Una venta adicional de 15 al día 1 desplaza el equilibrio al día 2.5. Para herramientas con el mismo excedente y tasa de 7 por día se necesitan 8.57 días aproximadamente. Poder volver a vender antes del equilibrio depende del lote y la liquidez.
- **Ejemplo de liquidez:** con objetivo de 28 engranajes, saldo cero y ciclo de 7 días en Normal, hay 2 disponibles tras medio día, 4 tras un día y 28 tras siete si no hay movimientos. Un lote de precio constante de 3 puede cobrarse a los 0.75 días si los otros límites lo permiten. Al séptimo día no se añade una segunda reposición.

### Transporte físico y directorio

- Permitir ganancias entre regiones por escasez finita. En persona no hay tarifa. Fuera del alcance físico, exigir comercio instantáneo habilitado y comerciante conocido vigente. Calcular distancia real jugador–comerciante en el servidor en cada confirmación. Rechazar destino eliminado, dimensión distinta o posición no verificable.
- Cobrar por ambos flujos remotos sobre volumen bruto equivalente, distancia y clase de carga, con tarifa mínima positiva y redondeo al final. Mostrar coste antes de confirmar. Calibrar para que una ruta remota equivalente rinda menos que la física. Rechazar venta remota de saldo negativo sin consentimiento explícito.
- `LastVisitedSnapshot` conserva información histórica; `LiveKnownTraders` actualiza información sin conceder permiso de compra. Las instantáneas personales nunca autorizan gastar dos veces el stock. Para entidades descargadas usar estado compartido persistido y conciliar movimientos pendientes una sola vez al cargar. Si no hay estado fiable permitir solo consulta.

### Valoración e integración

- Identidad completa `dominio:código` más atributos económicos relevantes. Respetar exclusiones obligatorias de moneda y objetos internos. Prioridad: administrador, definición de integración, tabla propia, listas comerciales verificadas, receta verificable. Dentro de cada nivel gana coincidencia exacta y luego patrón más específico. Diagnosticar empates ambiguos; no depender del orden de carga.
- Definiciones JSON por dominio con `baseValue`, `category`, `economicGroup`, `equivalentUnits`, `demandCapacity`, `dailyConsumption`, `tradeable` y patrones. Exponer procedencia y confianza. Una semejanza de nombre solo sugiere clasificación. Sin evidencia suficiente excluir por defecto, explicar y permitir definición explícita.
- Para cada proceso conocido calcular la ruta válida más barata por unidad de salida, descontando retornos, conservando coste total entre coproductos e incluyendo desgaste, combustible y trabajo verificables. Evitar primas por ensamblaje gratuito. Descartar rutas incompletas. Ciclos sin ancla quedan excluidos; conversiones reversibles comparten equivalencias y presupuesto. Verificar cadenas completas con precios efectivos y redondeo.
- Probar adaptadores de grilla, cocción, fundición, forja y procesos de terceros mediante fixtures. Procesos sin información suficiente siguen la política de desconocidos. No valorar contenido de contenedores como si estuvieran vacíos; rechazar contenido no verificable.

### Migración automática

1. Antes de habilitar comercio, respaldar datos originales de `tradersoverhaul_world_saturation`, `tradersoverhaul_saturation_caps`, `tradersoverhaul_known_traders` y configuración efectiva. Distinguir ausencia de datos, versión desconocida y corrupción. Mantener el respaldo sin sobrescribir.
2. Conservar dinero, existencias, descubrimientos personales, permisos, preferencias y ajustes compatibles. Usar `Custom` para ajustes previos personalizados. Traducir límites explícitos; retirar el valor general heredado de dos unidades. Documentar la correspondencia de cada parámetro anterior.
3. Proyectar saturación local activa al día de migración y convertirla mediante valores de referencia. Usar el registro de unidades como respaldo de ventas sin dato local, sin sumar dos veces. Mantener restricciones globales explícitas solo hasta su vencimiento original, salvo configuración mundial expresa. No inventar ventas locales a partir de un agregado global.
4. Preferir inventario vivo sobre copias personales. Ante instantáneas contradictorias sin fuente fiable aplazar comercio remoto hasta reconciliar. Validar totales, identificadores y fechas en almacenamiento temporal, publicar la nueva versión y marcar la migración una sola vez.
5. Tras interrupción reanudar desde el último estado íntegro. Si falla la validación conservar originales y bloquear operaciones afectadas con diagnóstico. Probar restauración conjunta de respaldo y versión anterior antes de reabrir comercio.

### Matriz mínima de aceptación

Aplicar a cada caso los perfiles pertinentes, compra/venta/mixto, local/remoto y SP/MP. Combinar por pares las dimensiones restantes y ejecutar las interacciones críticas indicadas en conjunto.

| ID | Casos | Resultado exigido |
|---|---|---|
| P01 | Valor cero, negativo, no finito, extremo; cantidad cero o fuera de rango | Rechazo sin mutación ni desbordamiento |
| P02 | Lotes 1, 2, 3, 4, 63, 64, 65, 128; pila máxima 1; límite 2 y lote 64 | Nunca consumir sobre capacidad; indicar mínimo y remanente |
| P03 | Techo 0.85, 1 y 1.01; pagos alrededor de medio engranaje; descuentos | Margen efectivo preservado incluso con residuos |
| P04 | Una pila, cinco espacios, permutaciones y operaciones sucesivas equivalentes | Mismo valor acumulado con fracciones, reservas y unidades al mismo instante |
| P05 | Ofertas repetidas, tamaños distintos, última unidad agotada, cambio de necesidad | Compra y devolución local sin beneficio, incluso entre vecinos |
| P06 | Durabilidad bajo/en/sobre umbral, frescura, variantes, contenidos, atributos distintos | Condición coherente y sin mezcla de bienes no equivalentes |
| M01 | Reserva cero, objetivo cero, puntos de curva, capacidad exacta y exceso | Precio de adquisición no creciente al vender; corte sin sobrepasar |
| M02 | Mismo lugar, borde de radio ±1, radio cero, zonas lejanas, otra dimensión | Difusión continua y acotada, sin eco ni bloqueo lejano |
| M03 | Dos jugadores consumen demanda, variantes de una familia, familias independientes | Un presupuesto compartido por mercado y familia; aislamiento del resto |
| M04 | Día parcial, salto anual, reloj atrás, pausa, recarga repetida | Recuperación acotada, sin doble cómputo ni tiempo negativo |
| SP01 | Único comerciante, jugador solo vende, caja vacía y familia saturada | Vuelve a aceptar un lote viable por consumo y liquidez autónomos; comprobar los ejemplos numéricos |
| SP02 | Dormir, explorar con zona descargada, permanecer cerca, cerrar partida y volver | A igual avance de calendario y sin operaciones, misma siguiente cotización y fondos; cero avance fuera del mundo |
| SP03 | Venta intermedia, compra del jugador, refresco físico y cambio de perfil a mitad del plazo | Integrar cada tramo una vez; ni reinicio general ni doble ingreso ni crédito retroactivo |
| SP04 | Lote mayor que capacidad, precio superior al capital objetivo, familia sin interés o sin oferta | Identificar bloqueo sin fecha ficticia; distinguir espera, intervención y venta de otros bienes |
| SP05 | Mismo historial en SP y servidor con un jugador; conectar y desconectar observadores | Misma evolución económica con idéntico calendario, ajustes y transacciones |
| SP06 | Plazo 0, 30 días, consulta diaria, reinicio y venta en otra familia | Sin límite se mantienen tasas originales; con límite se alcanza equilibrio en plazo sin reiniciar el reloj |
| E01 | Nueve oficios, arquetipo desconocido, pedido excepcional y producción industrial | Acceso general, rechazo justificado y misma capacidad para igual producto manual o automatizado |
| E02 | Escasez, excedente, reposición y consultas repetidas de ambos precios | Precios vinculados al ancla, dentro de bandas y sin rentabilidad circular local |
| R01 | Una entrega frente a entregas divididas, herramientas usadas, escaparate lleno y expiración | Misma cuota elegible, atributos intactos, sin duplicar mercancía ni consumo |
| R02 | Dos compradores, vendedor original, compra remota, reinicio y mod ausente | Una transferencia por pieza, sin reiniciar vigencia ni generar progreso circular |
| G01 | B=40, 1/2/3 familias, umbral exacto, múltiples variantes y 20 jugadores | 0/2/3 puntos por ciclo para todo el mercado; sin bonificación por volumen excedente |
| G02 | SP solo vende desde equilibrio, consumo diferido, reventa y devolución entre ciclos | Solo puntúa suministro efectivamente absorbido una vez; progreso posible sin compras |
| G03 | Ascenso, cotización abierta, inactividad, salto de 365 días y guardado en el cierre | Mismo resultado que avanzar día a día; sin emisión inmediata, puntos duplicados ni pérdida por ausencia |
| G04 | Migración, cambio de dificultad, desactivar y reactivar, mover y reemplazar entidad | Identidad estable, sin puntos retroactivos ni multiplicadores acumulados |
| M05 | Estaciones opuestas, clima desconocido, pedido agotado, evento simultáneo | Factores acotados; expirar o consumir una vez |
| M06 | Ida y vuelta regional, almacenamiento estacional, repetición sin avance de tiempo | Puede haber beneficio inicial por escasez; se agota y no se regenera al consultar |
| T01 | Fondos exactos, insuficientes, saldo cero, inventario lleno, fallo de entrega | Confirmación íntegra o restitución de dinero, artículos, reservas y créditos |
| T02 | Dos compradores de última unidad, confirmación repetida, desconexión, reconexión | Una sola liquidación; segunda cotización invalidada |
| T03 | Cambio de precio, configuración, posición, condición, ciclo o stock durante diálogo | Recalcular y pedir confirmación sin cobrar |
| T04 | Ambos modos del directorio × comercio instantáneo activo/inactivo × entidad cargada/descargada | Respeto de permisos, revisión y fuente económica única |
| T05 | Carrito mixto neto cero, distancia umbral, carga fraccionada y dos tramos remotos | Tarifa sobre flujos brutos, visible y positiva fuera de alcance; ventaja física |
| T06 | Recarga de entidad tras venta remota, reposición simultánea y reinicio | Sin duplicación de stock, capital, tarifa ni consumo |
| V01 | Mil desconocidos, nombres idénticos en dominios distintos, receta incompleta | Sin valoración por nombre ni ingresos por desconocidos |
| V02 | Recetas alternativas, salidas múltiples, catalizador retornado, herramientas, ciclos y automatización | Coste conservador independiente del orden; sin ciclo gratuito rentable |
| V03 | Excepción exacta, patrones solapados, exclusión obligatoria, JSON inválido | Precedencia reproducible y diagnóstico localizado |
| V04 | Retirar, actualizar y reinstalar mod; renombrar familia con equivalencia declarada | Sin pérdida ni duplicación de reservas; cotizaciones antiguas invalidadas |
| C01 | Cinco perfiles, personalizado, herencia por mundo, cambio en caliente, usuario sin permisos | Autoridad del servidor y dificultad monotónica a igualdad de estado, admitiendo empates por límites |
| C02 | Alternar perfiles, guardar, restaurar y repetir en el mismo día | Sin recarga de fondos, regeneración de demanda ni revalorización de créditos acumulados |
| S01 | Mundo nuevo, antiguo vacío, saturación parcial, topes solapados, múltiples jugadores | Migración automática idempotente; saldos y existencias conciliados |
| S02 | Corte en cada fase de migración, archivo truncado, versión futura, restauración | Recuperación reproducible sin sobrescribir respaldo ni reiniciar silenciosamente |
| S03 | Guardar y recargar a mitad de ruta con residuos, pedidos y comerciantes descargados | Misma siguiente cotización y liquidación que sin reinicio |
| U01 | Cliente incompatible, estado antiguo, cuatro idiomas, textos largos, escalas distintas | Mensajes legibles y misma cifra entre vista previa y confirmación vigente |

### Simulación y criterio de cierre

- En SP simular también una base aislada con un solo comerciante, sin comercio remoto, rutas ni compras del jugador. Medir por familia y perfil los días hasta el siguiente lote viable, el equilibrio y la recuperación de caja tras una venta habitual y tras saturación máxima. Contrastar la estimación de interfaz con el primer instante viable. Exigir recuperación finita para todo lote viable en equilibrio con presupuesto y capital objetivo suficientes, sin intervención de otros jugadores.

- Ejecutar 365 días con semillas fijas por perfil para 1 y 20 jugadores, nueve arquetipos y regiones conectadas y aisladas. Incluir agricultor, minero, herrero, cazador, artesano, explorador y transportista. Comparar ingresos netos por día, hora de trabajo y capital invertido, descontando insumos, viajes, desgaste y tarifas.
- Incluir 10 000 unidades de arcilla, 500 herramientas, oferta diversificada, interrupción de suministro, mercados sin actividad y ventas repartidas entre variantes. Registrar precios, rechazos por motivo, circulación monetaria, tiempo de recuperación y concentración de ganancias por profesión.
- Exigir cero operaciones duplicadas, reservas fuera de límites, diferencias contables sin causa o ciclos locales gratuitos rentables. Conciliar emisión y retirada de moneda con reposición y tarifas declaradas. Comprobar que el retorno mediano de una cesta fija no mejora al subir dificultad.
- Comparar con la referencia inicial el coste por cotización, memoria y tamaño del guardado. Verificar que una consulta local no recorre todos los comerciantes del mundo y que los registros expirados se podan sin afectar saldos. Documentar mediciones, calibración y regresiones antes de cerrar.
