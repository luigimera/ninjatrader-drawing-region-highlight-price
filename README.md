# ninjatrader-new

## RegionHighlightYPrice (NinjaTrader 8 – Drawing Tool)

Región horizontal (como *Region highlight y*) que además **muestra los precios** de
ambos bordes y el tamaño de la región (puntos / ticks / $ / %).

### Instalación
1. Copiar `DrawingTools/RegionHighlightYPrice.cs` a  
   `Documents\NinjaTrader 8\bin\Custom\DrawingTools\`
2. En NinjaTrader: *New > NinjaScript Editor* → F5 (compilar).
3. En el gráfico: *Drawing tools* → **Region highlight y (price)**. Dos clics: precio inicial y final.

### Propiedades
- **General**: Color/Opacity del área, stroke *Anchor* (líneas punteadas en cada precio) y *Outline* (bordes superior/inferior).
- **Price labels**: mostrar precios, mostrar rango (None/Points/Ticks/Currency/Percent), alineación horizontal (Left/Center/Right), posición vertical (Inside/OnLine/Outside), fuente, color de texto, fondo y opacidad.
- **Data**: `Start Y` / `End Y` (precios) editables; los `Time` se ocultan con `IsXPropertiesVisible = false`, como el nativo.

### Uso
- Clic sobre una línea de borde para seleccionarla; arrastrar un borde cambia ese precio.
- Con la región seleccionada, arrastrar dentro de ella la mueve completa.
- Los precios se redondean al tick del instrumento.
