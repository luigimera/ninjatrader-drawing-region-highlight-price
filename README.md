# NinjaTrader 8 – Region Highlight Y (price)

Drawing tool `DrawingTools/RegionHighlightYPrice.cs`: es una copia estructural del
`RegionHighlightY` nativo (cursores, ancla central, z-order, autoscale, alertas, métodos
`Draw`) más la parte de precios.

## Instalación
1. Copiar `DrawingTools/RegionHighlightYPrice.cs` a `Documents\NinjaTrader 8\bin\Custom\DrawingTools\`
2. NinjaScript Editor → F5 (compilar).
3. Drawing tools → **Region highlight y (price)**. Dos clics: precio inicial y final.

## Igual que el nativo
- Propiedades General: Color/Opacity del área, *Anchor* (línea que une las anclas, visible al seleccionar), *Outline*.
- Data: `Start Y` / `End Y` (los `Time` están ocultos con `IsXPropertiesVisible = false`).
- Se dibuja detrás de las velas, respeta *Auto scale*, soporta alertas (Cross inside / outside).
- Interacción: arrastrar las anclas centrales cambia el precio; arrastrar un borde mueve la región.

## Añadido: precios
Grupo **Price labels**:
- **Price markers (axis)**: etiquetas de precio en el eje de cada borde (mismo mecanismo que `HorizontalLine`, `GetPriceMarkers`).
- **Show prices on chart**: precio de cada borde dentro del gráfico (alineación, posición vertical, fuente, colores).
- **Show range**: tamaño de la región en puntos / ticks / $ / %.

## Desde un indicador / estrategia
```csharp
Draw.RegionHighlightYPrice(this, "zona", 26500, 26800, Brushes.Goldenrod);
```
