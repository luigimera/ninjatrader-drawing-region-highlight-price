#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
#endregion

// ---------------------------------------------------------------------------
//  Region Highlight Y + Price
//
//  Igual que el "Region highlight y" nativo de NinjaTrader 8 (franja horizontal
//  que cubre todo el ancho del grafico entre dos precios), pero ademas muestra
//  en pantalla:
//     - el precio de cada borde (Start Y / End Y)
//     - el tamano de la region (puntos, ticks, dolares o porcentaje)
//
//  Instalacion: copiar este archivo a
//     Documents\NinjaTrader 8\bin\Custom\DrawingTools\
//  y compilar desde NinjaScript Editor (F5).
// ---------------------------------------------------------------------------

namespace NinjaTrader.NinjaScript.DrawingTools
{
	/// <summary>Que medida mostrar en el centro de la region.</summary>
	public enum RegionPriceRangeMode
	{
		None,
		Points,
		Ticks,
		Currency,
		Percent
	}

	/// <summary>Posicion horizontal de las etiquetas dentro del panel.</summary>
	public enum RegionPriceHAlign
	{
		Left,
		Center,
		Right
	}

	/// <summary>Posicion vertical de las etiquetas respecto a su linea.</summary>
	public enum RegionPriceVPlacement
	{
		Inside,
		OnLine,
		Outside
	}

	public class RegionHighlightYPrice : DrawingTool
	{
		private const int		cursorSensitivity	= 15;	// pixeles
		private const float		labelPadding		= 3f;
		private const float		labelMargin			= 6f;

		private ChartAnchor		editingAnchor;
		private double			lastMovePrice;

		#region Propiedades -> General

		[Display(Name = "Color - area", GroupName = "General", Order = 1)]
		public System.Windows.Media.Brush AreaBrush { get; set; }

		[Browsable(false)]
		public string AreaBrushSerialize
		{
			get { return Serialize.BrushToString(AreaBrush); }
			set { AreaBrush = Serialize.StringToBrush(value); }
		}

		[Range(0, 100)]
		[Display(Name = "Opacity - area (%)", GroupName = "General", Order = 2)]
		public int AreaOpacity { get; set; }

		[Display(Name = "Anchor", GroupName = "General", Order = 3)]
		public Stroke AnchorLineStroke { get; set; }

		[Display(Name = "Outline", GroupName = "General", Order = 4)]
		public Stroke OutlineStroke { get; set; }

		#endregion

		#region Propiedades -> Price labels

		[Display(Name = "Show prices", GroupName = "Price labels", Order = 1)]
		public bool ShowPrices { get; set; }

		[Display(Name = "Show range", GroupName = "Price labels", Order = 2)]
		public RegionPriceRangeMode RangeMode { get; set; }

		[Display(Name = "Horizontal align", GroupName = "Price labels", Order = 3)]
		public RegionPriceHAlign HorizontalAlign { get; set; }

		[Display(Name = "Vertical placement", GroupName = "Price labels", Order = 4)]
		public RegionPriceVPlacement VerticalPlacement { get; set; }

		[Display(Name = "Font", GroupName = "Price labels", Order = 5)]
		public SimpleFont Font { get; set; }

		[Display(Name = "Text color", GroupName = "Price labels", Order = 6)]
		public System.Windows.Media.Brush TextBrush { get; set; }

		[Browsable(false)]
		public string TextBrushSerialize
		{
			get { return Serialize.BrushToString(TextBrush); }
			set { TextBrush = Serialize.StringToBrush(value); }
		}

		[Display(Name = "Background color", GroupName = "Price labels", Order = 7)]
		public System.Windows.Media.Brush LabelBackgroundBrush { get; set; }

		[Browsable(false)]
		public string LabelBackgroundBrushSerialize
		{
			get { return Serialize.BrushToString(LabelBackgroundBrush); }
			set { LabelBackgroundBrush = Serialize.StringToBrush(value); }
		}

		[Range(0, 100)]
		[Display(Name = "Background opacity (%)", GroupName = "Price labels", Order = 8)]
		public int LabelBackgroundOpacity { get; set; }

		#endregion

		#region Propiedades -> Data

		// Las anclas guardan Time + Price, pero esta herramienta solo usa el precio.
		// IsBrowsable = false las oculta de la ventana Properties (por eso no aparecen
		// los campos Start/End Time); el precio se edita con Start Y / End Y de abajo.
		// Se aplica en el setter para que tambien valga al cargar un dibujo guardado.
		private ChartAnchor startAnchor;
		private ChartAnchor endAnchor;

		public ChartAnchor StartAnchor
		{
			get { return startAnchor; }
			set { startAnchor = value; if (startAnchor != null) startAnchor.IsBrowsable = false; }
		}

		public ChartAnchor EndAnchor
		{
			get { return endAnchor; }
			set { endAnchor = value; if (endAnchor != null) endAnchor.IsBrowsable = false; }
		}

		[XmlIgnore]
		[Display(Name = "Start Y", GroupName = "Data", Order = 1)]
		public double StartY
		{
			get { return StartAnchor != null ? StartAnchor.Price : 0; }
			set { if (StartAnchor != null) StartAnchor.Price = value; }
		}

		[XmlIgnore]
		[Display(Name = "End Y", GroupName = "Data", Order = 2)]
		public double EndY
		{
			get { return EndAnchor != null ? EndAnchor.Price : 0; }
			set { if (EndAnchor != null) EndAnchor.Price = value; }
		}

		#endregion

		public override IEnumerable<ChartAnchor> Anchors
		{
			get { return new[] { StartAnchor, EndAnchor }; }
		}

		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Name						= "Region highlight y (price)";
				Description					= "Region highlight Y que muestra los precios de inicio/fin y el tamano de la region.";
				DrawingState				= DrawingState.Building;

				StartAnchor					= new ChartAnchor { IsEditing = true, DrawingTool = this, DisplayName = "Start" };
				EndAnchor					= new ChartAnchor { IsEditing = true, DrawingTool = this, DisplayName = "End" };

				AreaBrush					= new SolidColorBrush(Color.FromRgb(0xD9, 0xFF, 0xFF));
				AreaBrush.Freeze();
				AreaOpacity					= 25;
				AnchorLineStroke			= new Stroke(Brushes.DarkGray, DashStyleHelper.Dash, 1f);
				OutlineStroke				= new Stroke(Brushes.Cyan, DashStyleHelper.Solid, 4f);

				ShowPrices					= true;
				RangeMode					= RegionPriceRangeMode.Points;
				HorizontalAlign				= RegionPriceHAlign.Right;
				VerticalPlacement			= RegionPriceVPlacement.Inside;
				Font						= new SimpleFont("Arial", 12);
				TextBrush					= Brushes.White;
				LabelBackgroundBrush		= Brushes.Black;
				LabelBackgroundOpacity		= 70;
			}
		}

		#region Helpers

		private Instrument GetInstrument()
		{
			return AttachedTo != null ? AttachedTo.Instrument : null;
		}

		private double RoundPrice(double price)
		{
			Instrument instrument = GetInstrument();
			return instrument != null ? instrument.MasterInstrument.RoundToTickSize(price) : price;
		}

		private string FormatPrice(double price)
		{
			Instrument instrument = GetInstrument();
			return instrument != null
				? instrument.MasterInstrument.FormatPrice(instrument.MasterInstrument.RoundToTickSize(price))
				: price.ToString("0.00");
		}

		private string FormatRange()
		{
			double points = Math.Abs(StartAnchor.Price - EndAnchor.Price);
			Instrument instrument = GetInstrument();

			switch (RangeMode)
			{
				case RegionPriceRangeMode.Points:
					return FormatPrice(points) + " pts";

				case RegionPriceRangeMode.Ticks:
					if (instrument == null || instrument.MasterInstrument.TickSize <= 0)
						return string.Empty;
					return Math.Round(points / instrument.MasterInstrument.TickSize).ToString("0") + " ticks";

				case RegionPriceRangeMode.Currency:
					if (instrument == null)
						return string.Empty;
					return "$" + (points * instrument.MasterInstrument.PointValue).ToString("N2");

				case RegionPriceRangeMode.Percent:
					double baseline = Math.Min(Math.Abs(StartAnchor.Price), Math.Abs(EndAnchor.Price));
					if (baseline <= 0)
						return string.Empty;
					return (points / baseline * 100.0).ToString("0.00") + "%";
			}
			return string.Empty;
		}

		private float GetY(ChartScale chartScale, double price)
		{
			return (float) chartScale.GetYByValue(price);
		}

		/// <summary>Ancla cuya linea esta cerca del puntero (solo distancia vertical).</summary>
		private ChartAnchor GetAnchorNear(ChartScale chartScale, double y)
		{
			double ds = Math.Abs(GetY(chartScale, StartAnchor.Price) - y);
			double de = Math.Abs(GetY(chartScale, EndAnchor.Price) - y);
			if (Math.Min(ds, de) > cursorSensitivity)
				return null;
			return ds <= de ? StartAnchor : EndAnchor;
		}

		private bool IsInsideRegion(ChartScale chartScale, double y)
		{
			float ys = GetY(chartScale, StartAnchor.Price);
			float ye = GetY(chartScale, EndAnchor.Price);
			return y >= Math.Min(ys, ye) && y <= Math.Max(ys, ye);
		}

		#endregion

		#region Interaccion con el mouse

		public override Cursor GetCursor(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, Point point)
		{
			switch (DrawingState)
			{
				case DrawingState.Building:	return Cursors.Pen;
				case DrawingState.Moving:	return IsLocked ? Cursors.No : Cursors.SizeAll;
				case DrawingState.Editing:	return IsLocked ? Cursors.No : Cursors.SizeNS;
				default:
					if (GetAnchorNear(chartScale, point.Y) != null)
						return IsLocked ? Cursors.Arrow : Cursors.SizeNS;
					// Mover la region completa solo cuando ya esta seleccionada,
					// asi una region grande no bloquea el resto de objetos del grafico.
					if (IsSelected && IsInsideRegion(chartScale, point.Y))
						return IsLocked ? Cursors.Arrow : Cursors.SizeAll;
					return null;
			}
		}

		public override Point[] GetSelectionPoints(ChartControl chartControl, ChartScale chartScale)
		{
			ChartPanel chartPanel = chartControl.ChartPanels[chartScale.PanelIndex];
			double midX = chartPanel.X + chartPanel.W / 2.0;
			return new[]
			{
				new Point(midX, GetY(chartScale, StartAnchor.Price)),
				new Point(midX, GetY(chartScale, EndAnchor.Price))
			};
		}

		public override bool IsVisibleOnChart(ChartControl chartControl, ChartScale chartScale, DateTime firstTimeOnChart, DateTime lastTimeOnChart)
		{
			// La region abarca todo el ancho del grafico: siempre es visible en el eje X.
			return true;
		}

		public override void OnMouseDown(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			switch (DrawingState)
			{
				case DrawingState.Building:
					if (StartAnchor.IsEditing)
					{
						dataPoint.CopyDataValues(StartAnchor);
						dataPoint.CopyDataValues(EndAnchor);
						StartAnchor.Price	= RoundPrice(StartAnchor.Price);
						EndAnchor.Price		= StartAnchor.Price;
						StartAnchor.IsEditing = false;
					}
					else if (EndAnchor.IsEditing)
					{
						dataPoint.CopyDataValues(EndAnchor);
						EndAnchor.Price = RoundPrice(EndAnchor.Price);
						EndAnchor.IsEditing = false;
					}

					// Ambos puntos definidos -> termina la construccion
					if (!StartAnchor.IsEditing && !EndAnchor.IsEditing)
					{
						DrawingState = DrawingState.Normal;
						IsSelected = false;
					}
					break;

				case DrawingState.Normal:
					if (IsLocked)
						return;

					double mouseY = GetY(chartScale, dataPoint.Price);
					editingAnchor = GetAnchorNear(chartScale, mouseY);

					if (editingAnchor != null)
					{
						editingAnchor.IsEditing = true;
						DrawingState = DrawingState.Editing;
					}
					else if (IsSelected && IsInsideRegion(chartScale, mouseY))
					{
						lastMovePrice = dataPoint.Price;
						DrawingState = DrawingState.Moving;
					}
					else
					{
						IsSelected = false;
					}
					break;
			}
		}

		public override void OnMouseMove(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			if (IsLocked && DrawingState != DrawingState.Building)
				return;

			switch (DrawingState)
			{
				case DrawingState.Building:
					if (EndAnchor.IsEditing && !StartAnchor.IsEditing)
						EndAnchor.Price = RoundPrice(dataPoint.Price);
					break;

				case DrawingState.Editing:
					if (editingAnchor != null)
						editingAnchor.Price = RoundPrice(dataPoint.Price);
					break;

				case DrawingState.Moving:
					double delta = dataPoint.Price - lastMovePrice;
					StartAnchor.Price	= RoundPrice(StartAnchor.Price + delta);
					EndAnchor.Price		= RoundPrice(EndAnchor.Price + delta);
					lastMovePrice		= dataPoint.Price;
					break;
			}
		}

		public override void OnMouseUp(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			if (DrawingState == DrawingState.Editing || DrawingState == DrawingState.Moving)
				DrawingState = DrawingState.Normal;

			if (editingAnchor != null)
				editingAnchor.IsEditing = false;
			editingAnchor = null;
		}

		#endregion

		#region Render

		public override void OnRender(ChartControl chartControl, ChartScale chartScale)
		{
			// Antes del primer clic todavia no hay precio definido
			if (DrawingState == DrawingState.Building && StartAnchor.IsEditing)
				return;

			float panelX = ChartPanel.X;
			float panelY = ChartPanel.Y;
			float panelW = ChartPanel.W;
			float panelH = ChartPanel.H;

			float yStart	= GetY(chartScale, StartAnchor.Price);
			float yEnd		= GetY(chartScale, EndAnchor.Price);
			float top		= Math.Min(yStart, yEnd);
			float bottom	= Math.Max(yStart, yEnd);

			// Region completamente fuera del panel
			if (bottom < panelY || top > panelY + panelH)
				return;

			RenderTarget.AntialiasMode = SharpDX.Direct2D1.AntialiasMode.PerPrimitive;

			// 1) Area
			if (AreaBrush != null && AreaOpacity > 0)
			{
				using (SharpDX.Direct2D1.Brush areaDx = AreaBrush.ToDxBrush(RenderTarget))
				{
					areaDx.Opacity = AreaOpacity / 100f;
					RenderTarget.FillRectangle(new SharpDX.RectangleF(panelX, top, panelW, bottom - top), areaDx);
				}
			}

			// 2) Contorno (lineas superior e inferior)
			DrawHorizontalLine(OutlineStroke, panelX, panelW, top);
			DrawHorizontalLine(OutlineStroke, panelX, panelW, bottom);

			// 3) Lineas de ancla
			DrawHorizontalLine(AnchorLineStroke, panelX, panelW, yStart);
			DrawHorizontalLine(AnchorLineStroke, panelX, panelW, yEnd);

			// 4) Precios
			if (ShowPrices || RangeMode != RegionPriceRangeMode.None)
				DrawLabels(top, bottom, panelX, panelY, panelW, panelH);
		}

		private void DrawHorizontalLine(Stroke stroke, float x, float width, float y)
		{
			if (stroke == null || stroke.Brush == null)
				return;

			stroke.RenderTarget = RenderTarget;
			RenderTarget.DrawLine(
				new SharpDX.Vector2(x, y),
				new SharpDX.Vector2(x + width, y),
				stroke.BrushDX, stroke.Width, stroke.StrokeStyle);
		}

		private void DrawLabels(float top, float bottom, float panelX, float panelY, float panelW, float panelH)
		{
			if (TextBrush == null || Font == null)
				return;

			// El precio mas alto siempre va arriba (Y de pantalla menor).
			double topPrice		= Math.Max(StartAnchor.Price, EndAnchor.Price);
			double bottomPrice	= Math.Min(StartAnchor.Price, EndAnchor.Price);

			using (SharpDX.DirectWrite.TextFormat textFormat = Font.ToDirectWriteTextFormat())
			using (SharpDX.Direct2D1.Brush textDx = TextBrush.ToDxBrush(RenderTarget))
			using (SharpDX.Direct2D1.Brush backDx = LabelBackgroundBrush != null ? LabelBackgroundBrush.ToDxBrush(RenderTarget) : null)
			{
				textFormat.TextAlignment	= SharpDX.DirectWrite.TextAlignment.Leading;
				textFormat.WordWrapping		= SharpDX.DirectWrite.WordWrapping.NoWrap;
				if (backDx != null)
					backDx.Opacity = LabelBackgroundOpacity / 100f;

				float regionHeight = bottom - top;

				// --- Precios (borde superior e inferior)
				if (ShowPrices)
				{
					using (SharpDX.DirectWrite.TextLayout topLayout = CreateLayout(FormatPrice(topPrice), textFormat))
					using (SharpDX.DirectWrite.TextLayout botLayout = CreateLayout(FormatPrice(bottomPrice), textFormat))
					{
						float topBoxH = topLayout.Metrics.Height + 2 * labelPadding;
						float botBoxH = botLayout.Metrics.Height + 2 * labelPadding;

						float topY, botY;
						switch (VerticalPlacement)
						{
							case RegionPriceVPlacement.Outside:
								topY = top - topBoxH;
								botY = bottom;
								break;
							case RegionPriceVPlacement.OnLine:
								topY = top - topBoxH / 2f;
								botY = bottom - botBoxH / 2f;
								break;
							default: // Inside
								topY = top;
								botY = bottom - botBoxH;
								break;
						}

						// Si la linea esta fuera de la pantalla, la etiqueta se pega al borde del panel.
						topY = Clamp(topY, panelY, panelY + panelH - topBoxH);
						botY = Clamp(botY, panelY, panelY + panelH - botBoxH);

						DrawLabel(topLayout, textDx, backDx, panelX, panelW, topY);
						DrawLabel(botLayout, textDx, backDx, panelX, panelW, botY);
					}
				}

				// --- Rango (centro de la parte visible de la region)
				if (RangeMode != RegionPriceRangeMode.None)
				{
					string rangeText = FormatRange();
					if (!string.IsNullOrEmpty(rangeText))
					{
						using (SharpDX.DirectWrite.TextLayout rangeLayout = CreateLayout(rangeText, textFormat))
						{
							float boxH = rangeLayout.Metrics.Height + 2 * labelPadding;

							// Alto minimo de region para que no se pise con las etiquetas de precio
							float needed = boxH;
							if (ShowPrices)
							{
								if (VerticalPlacement == RegionPriceVPlacement.Inside)		needed = boxH * 3f;
								else if (VerticalPlacement == RegionPriceVPlacement.OnLine)	needed = boxH * 2f;
							}

							float visTop	= Math.Max(top, panelY);
							float visBottom	= Math.Min(bottom, panelY + panelH);

							if (regionHeight >= needed && visBottom - visTop >= boxH)
							{
								float y = (visTop + visBottom) / 2f - boxH / 2f;
								DrawLabel(rangeLayout, textDx, backDx, panelX, panelW, y);
							}
						}
					}
				}
			}
		}

		private SharpDX.DirectWrite.TextLayout CreateLayout(string text, SharpDX.DirectWrite.TextFormat textFormat)
		{
			return new SharpDX.DirectWrite.TextLayout(
				NinjaTrader.Core.Globals.DirectWriteFactory, text, textFormat, 1000f, textFormat.FontSize * 3f);
		}

		private void DrawLabel(SharpDX.DirectWrite.TextLayout layout, SharpDX.Direct2D1.Brush textDx, SharpDX.Direct2D1.Brush backDx,
								float panelX, float panelW, float y)
		{
			float boxW = layout.Metrics.Width + 2 * labelPadding;
			float boxH = layout.Metrics.Height + 2 * labelPadding;

			float x;
			switch (HorizontalAlign)
			{
				case RegionPriceHAlign.Left:	x = panelX + labelMargin;							break;
				case RegionPriceHAlign.Center:	x = panelX + (panelW - boxW) / 2f;					break;
				default:						x = panelX + panelW - boxW - labelMargin;			break;
			}

			if (backDx != null && LabelBackgroundOpacity > 0)
				RenderTarget.FillRectangle(new SharpDX.RectangleF(x, y, boxW, boxH), backDx);

			RenderTarget.DrawTextLayout(
				new SharpDX.Vector2(x + labelPadding, y + labelPadding),
				layout, textDx, SharpDX.Direct2D1.DrawTextOptions.NoSnap);
		}

		private static float Clamp(float value, float min, float max)
		{
			if (max < min)
				return min;
			return Math.Max(min, Math.Min(max, value));
		}

		#endregion
	}
}
