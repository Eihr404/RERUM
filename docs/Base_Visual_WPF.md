# RERUM — Base visual WPF

El bloque A.1 de Persona A está implementado y validado localmente. Traduce la estructura del prototipo académico a WPF nativo sobre .NET 10. El cliente conserva su única referencia de proyecto a `Rerum.Contracts`.

## Referencias y adaptaciones

`docs/referencia-visual/App.tsx` e `index.css` proporcionaron la estructura del menú, los grupos, la barra superior, la jerarquía del dashboard y la presentación de módulos. La descripción del login aportó el panel de marca y la tarjeta de acceso. En la carpeta disponible estaban los dos logotipos originales en PNG. Se copiaron como recursos WPF, conservando sus proporciones y transparencia. `dashboard.webp` no estaba disponible.

El cliente empaqueta los logotipos e iconos nativos y usa Segoe UI, ya que no se encontró una copia local distribuible de Inter. Los datos de ejemplo, las cuentas de demostración y las dependencias web del prototipo se excluyeron del producto. Los archivos originales de referencia se mantienen fuera del cambio propuesto. El prototipo React contiene credenciales demostrativas y datos de muestra. Si se incorpora como referencia al repositorio, publicar primero una versión depurada y verificar su contenido.

## Recursos para los módulos

Los recursos se cargan en `App.xaml`. `Fundamentos.xaml` define fuentes, marcas, espaciados y radios. `TemaClaro.xaml` y `TemaOscuro.xaml` publican las mismas claves semánticas. Usar `DynamicResource` para pinceles semánticos que cambian de tema y `StaticResource` para estilos y recursos de marca.

| Uso | Recurso |
|---|---|
| Título, sección e indicadores | `EncabezadoPagina`, `TituloPagina`, `PanelSeccion`, `PanelGrafico`, `Tarjeta`, `TarjetaIndicador` |
| Acciones | `BotonPrimario`, `BotonSecundario`, `BotonPeligro`, `BotonIcono`, `BotonTema`, `AccionesFila` |
| Filtros, tablas y paginación | `BarraFiltros`, `BuscadorModulo`, estilos nativos de `TextBox`, `PasswordBox`, `ComboBox`, `DatePicker`, `CheckBox`, `DataGrid`, encabezados y celdas. `PaginacionModulo` recibe `Resumen`, `Anterior` y `Siguiente` del ViewModel. |
| Estados | `EtiquetaEstado`, `EstadoVacio`, plantilla `EstadoCarga`, `MensajeError` y `Notificacion`. Usar texto además de color. En errores usar el pincel semántico `Error` para el texto destacado. |
| Confirmación | `ConfirmacionWindow` recibe ventana propietaria, título y mensaje. Mostrar con `ShowDialog()` y ejecutar la operación solo si devuelve `true`. |
| Marca y acceso | `TarjetaAcceso`, `PanelMarcaAcceso`, `FondoMarcaAcceso`, `LogoCompleto` y `LogoCompacto` |

Por ejemplo, un módulo puede colocar un `WrapPanel` dentro de `BarraFiltros`, enlazar un `TextBox` con `BuscadorModulo`, usar `PaginacionModulo` como `ContentTemplate` de su control de paginación y definir `Consultar` y `Editar` como comandos de fila para `AccionesFila`. Los módulos deben exponer nombres de automatización para iconos y conservar foco visible. Los gráficos actuales representan estados sin datos.

## Integración del acceso real por Persona B

Tomar `AccesoPendienteWindow` como referencia de composición y reutilizar los estilos de acceso y los controles WPF comunes. Persona B implementará credenciales, estado de carga, cambio obligatorio de contraseña y sesión contra la API. El flujo real deberá abrir el shell únicamente después de validar identidad del servidor y sesión. El ViewModel del shell deberá recibir el perfil, estado de conexión, navegación y acciones según los datos reales. La API determina los permisos de las operaciones. El cliente mantiene la configuración del destino por fuera de las vistas para admitir configuración manual y descubrimiento posterior.

Tras la integración de seguridad, el arranque normal abre el login real y permite configurar el destino antes de autenticarse. El shell se abre tras validar la sesión y completar un cambio de contraseña obligatorio si corresponde. El argumento de previsualización se reconoce solo al compilar en Debug y el shell muestra un título distintivo. La compilación Release siempre arranca en el login, incluso si recibe el argumento.

```powershell
dotnet run --project src/Rerum.Desktop -c Debug -- --previsualizar-ui
dotnet run --project src/Rerum.Desktop -c Release -- --previsualizar-ui
```

## Ajustes de cierre A.1

La barra superior ancla el buscador a la izquierda y agrupa las acciones, perfil y conexión a la derecha. El grupo puede ocupar varias filas. Las barras de desplazamiento siguen el tema. La del menú reserva su propio espacio, incluso con el menú contraído. `PanelAdaptable` distribuye las acciones rápidas y las tarjetas en columnas de ancho uniforme que aprovechan el espacio disponible.

## Validación visual manual

El desarrollador confirmó ambos temas, los logotipos, la navegación, el menú contraíble, el redimensionamiento, la legibilidad, el teclado y el uso sin Internet. Tras los ajustes de cierre se comprobó nuevamente el arranque WPF, la navegación, el menú, el tema y el diseño en las dos dimensiones documentadas.

1. En Debug, comprobar el panel, acciones deshabilitadas, controles de tema y menú, rótulos de grupos, selección verde y rutas con estado pendiente. Contraer y expandir para revisar el isotipo y el logotipo.
2. Repetir en 1366 × 768 y 1920 × 1080, con escalado de Windows al 100 % y al 150 %. Redimensionar y revisar el desplazamiento tanto del menú como del contenido, la legibilidad de los títulos y el ajuste de la barra superior.
3. Usar Tab, Mayús+Tab, flechas de navegación y Espacio. Revisar foco visible, acceso a elementos bajo desplazamiento y contrastes en ambos temas.
4. Probar Release con y sin el argumento de previsualización. Debe quedarse en la vista de acceso pendiente. Ejecutar con Internet desconectado para confirmar carga local de recursos.
