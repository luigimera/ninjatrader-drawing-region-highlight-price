#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
#endregion

// ---------------------------------------------------------------------------
//  Region Highlight Y (price)
//
//  Estructura identica al RegionHighlightY nativo de NinjaTrader 8 (cursores, ancla
//  central, z-order, autoscale, alertas, metodos Draw...) mas la parte de precios:
//
//    - Price markers: etiquetas en el eje de precios en cada borde de la region
//      (mismo mecanismo que usa HorizontalLine: GetPriceMarkers).
//    - Etiquetas sobre el grafico: precio de cada borde + tamano de la region
//      (puntos, ticks, dolares o porcentaje).
//
//  Instalacion: copiar a  Documents\NinjaTrader 8\bin\Custom\DrawingTools\
//  y compilar desde el NinjaScript Editor (F5).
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

	/// <summary>Posicion vertical de las etiquetas respecto a su borde.</summary>
	public enum RegionPriceVPlacement
	{
		Inside,
		OnLine,
		Outside
	}

	/// <summary>
	/// Region highlight Y que ademas muestra los precios de sus bordes.
	/// </summary>
	public class RegionHighlightYPrice : DrawingTool
	{
		private				int							areaOpacity;
		private				Brush						areaBrush;
		private	readonly	DeviceBrush					areaBrushDevice			= new DeviceBrush();
		private	const		double						cursorSensitivity		= 15;
		private				ChartAnchor					editingAnchor;
		private				bool						hasSetZOrder;

		private	const		float						labelPadding			= 3f;
		private	const		float						labelMargin				= 6f;

		public override bool SupportsAlerts => true;

		public override IEnumerable<ChartAnchor> Anchors => new[] { StartAnchor, EndAnchor };

		public override object Icon => Gui.Tools.Icons.DrawRegionHighlightY;

		#region Propiedades nativas (General)

		[Display(ResourceType = typeof(Custom.Resource), Name = "NinjaScriptDrawingToolRiskRewardAnchorLineStroke", GroupName = "NinjaScriptGeneral", Order = 5)]
		public Stroke AnchorLineStroke { get; set; }

		[XmlIgnore]
		[Display(ResourceType = typeof(Custom.Resource), Name = "NinjaScriptDrawingToolShapesAreaBrush", GroupName = "NinjaScriptGeneral", Order = 3)]
		public Brush AreaBrush
		{
			get => areaBrush;
			set
			{
				areaBrush = value;
				if (areaBrush != null)
				{
					if (areaBrush.IsFrozen)
						areaBrush = areaBrush.Clone();
					areaBrush.Opacity = areaOpacity / 100d;
					areaBrush.Freeze();
				}
				areaBrushDevice.Brush = null;
			}
		}

		[Browsable(false)]
		public string AreaBrushSerialize
		{
			get => Serialize.BrushToString(AreaBrush);
			set => AreaBrush = Serialize.StringToBrush(value);
		}

		[Range(0, 100)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "NinjaScriptDrawingToolAreaOpacity", GroupName = "NinjaScriptGeneral", Order = 4)]
		public int AreaOpacity
		{
			get => areaOpacity;
			set
			{
				areaOpacity = Math.Max(0, Math.Min(100, value));
				areaBrushDevice.Brush = null;
			}
		}

		// Las anclas se ocultan en el setter (no solo en SetDefaults): si NinjaTrader las
		// reconstruye (cargar workspace, plantilla, copiar el dibujo) la ancla nueva
		// llega con los campos Time visibles y hay que volver a ocultarlos.
		private ChartAnchor startAnchor;
		private ChartAnchor endAnchor;

		[Display(Order = 2)]
		public ChartAnchor EndAnchor
		{
			get => endAnchor;
			set { endAnchor = value; HideAnchorTime(endAnchor); }
		}

		[Display(ResourceType = typeof(Custom.Resource), Name = "NinjaScriptDrawingToolTextOutlineStroke", GroupName = "NinjaScriptGeneral", Order = 6)]
		public Stroke OutlineStroke { get; set; }

		[Display(Order = 1)]
		public ChartAnchor StartAnchor
		{
			get => startAnchor;
			set { startAnchor = value; HideAnchorTime(startAnchor); }
		}

		// solo importa el precio: oculta "Start Time" / "End Time" (igual que el nativo)
		private static void HideAnchorTime(ChartAnchor anchor)
		{
			if (anchor != null)
				anchor.IsXPropertiesVisible = false;
		}

		#endregion

		#region Propiedades de precios

		[Display(Name = "Price markers (axis)", GroupName = "Price labels", Order = 1)]
		public bool IsPriceMarkerVisible { get; set; }

		[Display(Name = "Show prices on chart", GroupName = "Price labels", Order = 2)]
		public bool ShowPrices { get; set; }

		[Display(Name = "Show range", GroupName = "Price labels", Order = 3)]
		public RegionPriceRangeMode RangeMode { get; set; }

		[Display(Name = "Horizontal align", GroupName = "Price labels", Order = 4)]
		public RegionPriceHAlign HorizontalAlign { get; set; }

		[Display(Name = "Vertical placement", GroupName = "Price labels", Order = 5)]
		public RegionPriceVPlacement VerticalPlacement { get; set; }

		[Display(Name = "Font", GroupName = "Price labels", Order = 6)]
		public SimpleFont Font { get; set; }

		[XmlIgnore]
		[Display(Name = "Text color", GroupName = "Price labels", Order = 7)]
		public Brush TextBrush { get; set; }

		[Browsable(false)]
		public string TextBrushSerialize
		{
			get => Serialize.BrushToString(TextBrush);
			set => TextBrush = Serialize.StringToBrush(value);
		}

		[XmlIgnore]
		[Display(Name = "Background color", GroupName = "Price labels", Order = 8)]
		public Brush LabelBackgroundBrush { get; set; }

		[Browsable(false)]
		public string LabelBackgroundBrushSerialize
		{
			get => Serialize.BrushToString(LabelBackgroundBrush);
			set => LabelBackgroundBrush = Serialize.StringToBrush(value);
		}

		[Range(0, 100)]
		[Display(Name = "Background opacity (%)", GroupName = "Price labels", Order = 9)]
		public int LabelBackgroundOpacity { get; set; }

		#endregion

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (areaBrushDevice != null)
				areaBrushDevice.RenderTarget = null;
		}

		#region Alertas (igual que el nativo)

		public override IEnumerable<AlertConditionItem> GetAlertConditionItems()
		{
			yield return new AlertConditionItem
			{
				Name					= Custom.Resource.NinjaScriptDrawingToolRegion,
				ShouldOnlyDisplayName	= true
			};
		}

		public override IEnumerable<Condition> GetValidAlertConditions() => new[] { Condition.CrossInside, Condition.CrossOutside };

		public override bool IsAlertConditionTrue(AlertConditionItem conditionItem, Condition condition, ChartAlertValue[] values,
													ChartControl chartControl, ChartScale chartScale)
		{
			double minPrice = Anchors.Min(a => a.Price);
			double maxPrice = Anchors.Max(a => a.Price);

			bool Predicate(ChartAlertValue v)
			{
				bool isInside = v.Value >= minPrice && v.Value <= maxPrice;
				return condition == Condition.CrossInside ? isInside : !isInside;
			}

			return MathHelper.DidPredicateCross(values, Predicate);
		}

		#endregion

		#region Price markers (eje de precios)

		public override bool GetPriceMarkersSupported() => IsPriceMarkerVisible;

		public override Dictionary<double, Brush> GetPriceMarkers(ChartControl chartControl, ChartPanel chartPanel)
		{
			if (!IsPriceMarkerVisible)
				return null;

			// antes del primer clic todavia no hay precio definido
			if (DrawingState == DrawingState.Building && StartAnchor.IsEditing)
				return null;

			Brush markerBrush = OutlineStroke != null && OutlineStroke.Brush != null ? OutlineStroke.Brush : Brushes.Goldenrod;

			// indexer (no Add): si ambos precios son iguales no debe lanzar excepcion
			Dictionary<double, Brush> markers = new Dictionary<double, Brush>();
			markers[StartAnchor.Price]	= markerBrush;
			markers[EndAnchor.Price]	= markerBrush;
			return markers;
		}

		#endregion

		#region Cursor / seleccion (igual que el nativo, modo Price)

		public override Cursor GetCursor(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, Point point)
		{
			switch (DrawingState)
			{
				case DrawingState.Building	: return Cursors.Pen;
				case DrawingState.Editing	: return IsLocked ? Cursors.No : Cursors.SizeNS;
				case DrawingState.Moving	: return IsLocked ? Cursors.No : Cursors.SizeAll;
				default:
					Point		startAnchorPixelPoint	= StartAnchor.GetPoint(chartControl, chartPanel, chartScale);
					ChartAnchor	closest					= GetClosestAnchor(chartControl, chartPanel, chartScale, cursorSensitivity, point);
					if (closest != null)
					{
						if (IsLocked)
							return Cursors.Arrow;
						return Cursors.SizeNS;
					}

					Point	endAnchorPixelPoint	= EndAnchor.GetPoint(chartControl, chartPanel, chartScale);
					Vector	totalVector			= endAnchorPixelPoint - startAnchorPixelPoint;
					if (MathHelper.IsPointAlongVector(point, startAnchorPixelPoint, totalVector, cursorSensitivity))
						return IsLocked ? Cursors.Arrow : Cursors.SizeAll;

					// check if cursor is along region edges
					foreach (Point anchorPoint in new[] { startAnchorPixelPoint, endAnchorPixelPoint })
						if (Math.Abs(anchorPoint.Y - point.Y) <= cursorSensitivity)
							return IsLocked ? Cursors.Arrow : Cursors.SizeAll;

					return null;
			}
		}

		public override Point[] GetSelectionPoints(ChartControl chartControl, ChartScale chartScale)
		{
			ChartPanel	chartPanel	= chartControl.ChartPanels[PanelIndex];
			Point		startPoint	= StartAnchor.GetPoint(chartControl, chartPanel, chartScale);
			Point		endPoint	= EndAnchor.GetPoint(chartControl, chartPanel, chartScale);

			double		middleX		= chartPanel.X + chartPanel.W / 2.0;
			Point		midPoint	= new Point((startPoint.X + endPoint.X) / 2, (startPoint.Y + endPoint.Y) / 2);
			return new[] { startPoint, midPoint, endPoint }.Select(p => new Point(middleX, p.Y)).ToArray();
		}

		public override bool IsVisibleOnChart(ChartControl chartControl, ChartScale chartScale, DateTime firstTimeOnChart, DateTime lastTimeOnChart)
		{
			if (DrawingState == DrawingState.Building)
				return true;

			// check if active y range highlight is on scale or cross through
			if (Anchors.Any(a => a.Price <= chartScale.MaxValue && a.Price >= chartScale.MinValue))
				return true;
			return StartAnchor.Price <= chartScale.MinValue && EndAnchor.Price >= chartScale.MaxValue
				|| EndAnchor.Price <= chartScale.MinValue && StartAnchor.Price >= chartScale.MaxValue;
		}

		public override void OnCalculateMinMax()
		{
			MinValue = double.MaxValue;
			MaxValue = double.MinValue;

			if (!IsVisible)
				return;

			foreach (ChartAnchor anchor in Anchors)
			{
				MinValue = Math.Min(anchor.Price, MinValue);
				MaxValue = Math.Max(anchor.Price, MaxValue);
			}
		}

		#endregion

		#region Mouse (igual que el nativo, modo Price)

		public override void OnMouseDown(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			switch (DrawingState)
			{
				case DrawingState.Building:

					// la region abarca todo el ancho: las anclas se centran en el grafico
					dataPoint.Time = chartControl.FirstTimePainted.AddSeconds((chartControl.LastTimePainted - chartControl.FirstTimePainted).TotalSeconds / 2);

					if (StartAnchor.IsEditing)
					{
						dataPoint.CopyDataValues(StartAnchor);
						StartAnchor.IsEditing = false;
						dataPoint.CopyDataValues(EndAnchor);
					}
					else if (EndAnchor.IsEditing)
					{
						dataPoint.Time		= StartAnchor.Time;
						dataPoint.SlotIndex	= StartAnchor.SlotIndex;

						dataPoint.CopyDataValues(EndAnchor);
						EndAnchor.IsEditing = false;
					}
					if (!StartAnchor.IsEditing && !EndAnchor.IsEditing)
					{
						DrawingState	= DrawingState.Normal;
						IsSelected		= false;
					}
					break;

				case DrawingState.Normal:
					Point point = dataPoint.GetPoint(chartControl, chartPanel, chartScale);
					editingAnchor = GetClosestAnchor(chartControl, chartPanel, chartScale, cursorSensitivity, point);
					if (editingAnchor != null)
					{
						editingAnchor.IsEditing = true;
						DrawingState			= DrawingState.Editing;
					}
					else
					{
						Cursor cursor = GetCursor(chartControl, chartPanel, chartScale, point);
						if (cursor == Cursors.SizeAll)
							DrawingState = DrawingState.Moving;
						else if (cursor == Cursors.SizeNS || cursor == Cursors.Arrow)
							DrawingState = DrawingState.Editing;
						else if (cursor == null)
							IsSelected = false;
					}
					break;
			}
		}

		public override void OnMouseMove(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			if (IsLocked && DrawingState != DrawingState.Building)
				return;

			if (DrawingState == DrawingState.Building && EndAnchor.IsEditing)
			{
				dataPoint.Time = chartControl.FirstTimePainted.AddSeconds((chartControl.LastTimePainted - chartControl.FirstTimePainted).TotalSeconds / 2);
				dataPoint.CopyDataValues(EndAnchor);
			}
			else if (DrawingState == DrawingState.Editing && editingAnchor != null)
				dataPoint.CopyDataValues(editingAnchor);
			else if (DrawingState == DrawingState.Moving)
				foreach (ChartAnchor anchor in Anchors)
					anchor.MoveAnchor(InitialMouseDownAnchor, dataPoint, chartControl, chartPanel, chartScale, this);
		}

		public override void OnMouseUp(ChartControl chartControl, ChartPanel chartPanel, ChartScale chartScale, ChartAnchor dataPoint)
		{
			if (DrawingState == DrawingState.Building)
				return;

			DrawingState	= DrawingState.Normal;
			editingAnchor	= null;
		}

		#endregion

		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Name								= "Region highlight y (price)";
				Description							= "Region highlight Y que muestra los precios de sus bordes y el tamano de la region.";

				AnchorLineStroke					= new Stroke(Brushes.DarkGray, DashStyleHelper.Dash, 1f);
				AreaBrush							= Brushes.Goldenrod;
				AreaOpacity							= 25;
				DrawingState						= DrawingState.Building;
				EndAnchor							= new ChartAnchor { DisplayName = Custom.Resource.NinjaScriptDrawingToolAnchorEnd, IsEditing = true, DrawingTool = this };
				OutlineStroke						= new Stroke(Brushes.Goldenrod, 2f);
				StartAnchor							= new ChartAnchor { DisplayName = Custom.Resource.NinjaScriptDrawingToolAnchorStart, IsEditing = true, DrawingTool = this };
				ZOrderType							= DrawingToolZOrder.AlwaysDrawnFirst;

				IsPriceMarkerVisible				= true;
				ShowPrices							= true;
				RangeMode							= RegionPriceRangeMode.None;
				HorizontalAlign						= RegionPriceHAlign.Right;
				VerticalPlacement					= RegionPriceVPlacement.Inside;
				Font								= new SimpleFont("Arial", 12);
				TextBrush							= Brushes.White;
				LabelBackgroundBrush				= Brushes.Black;
				LabelBackgroundOpacity				= 70;
			}
			else if (State == State.Terminated)
				Dispose();
		}

		#region Render

		public override void OnRender(ChartControl chartControl, ChartScale chartScale)
		{
			// Allow user to change ZOrder when manually drawn on chart
			if (!hasSetZOrder && !StartAnchor.IsNinjaScriptDrawn)
			{
				ZOrderType		= DrawingToolZOrder.Normal;
				ZOrder			= ChartPanel.ChartObjects.Min(z => z.ZOrder) - 1;
				hasSetZOrder	= true;
			}

			RenderTarget.AntialiasMode	= SharpDX.Direct2D1.AntialiasMode.PerPrimitive;
			Stroke outlineStroke		= OutlineStroke;
			outlineStroke.RenderTarget	= RenderTarget;
			ChartPanel chartPanel		= chartControl.ChartPanels[PanelIndex];

			// por seguridad: que los campos Time sigan ocultos aunque las anclas hayan sido reemplazadas
			HideAnchorTime(StartAnchor);
			HideAnchorTime(EndAnchor);

			// recenter region anchors to always be onscreen/centered
			double middleX = chartPanel.X + chartPanel.W / 2d;
			StartAnchor.UpdateXFromPoint(new Point(middleX, 0), chartControl, chartScale);
			EndAnchor.UpdateXFromPoint(new Point(middleX, 0), chartControl, chartScale);

			Point startPoint	= StartAnchor.GetPoint(chartControl, chartPanel, chartScale);
			Point endPoint		= EndAnchor.GetPoint(chartControl, chartPanel, chartScale);

			AnchorLineStroke.RenderTarget = RenderTarget;

			if (!IsInHitTest && AreaBrush != null)
			{
				if (areaBrushDevice.Brush == null)
				{
					Brush brushCopy			= areaBrush.Clone();
					brushCopy.Opacity		= areaOpacity / 100d;
					areaBrushDevice.Brush	= brushCopy;
				}
				areaBrushDevice.RenderTarget = RenderTarget;
			}
			else
			{
				areaBrushDevice.RenderTarget	= null;
				areaBrushDevice.Brush			= null;
			}

			// align to full pixel to avoid unneeded aliasing
			float strokePixAdjust = Math.Abs(outlineStroke.Width % 2d).ApproxCompare(0) == 0 ? 0.5f : 0f;

			float rectX		= chartPanel.X - outlineStroke.Width + strokePixAdjust;
			float rectY		= (float) startPoint.Y + strokePixAdjust;
			float rectW		= chartPanel.X + chartPanel.W + outlineStroke.Width * 2;
			float rectH		= (float) (endPoint.Y - startPoint.Y);
			SharpDX.RectangleF rect = new SharpDX.RectangleF(rectX, rectY, rectW, rectH);

			if (!IsInHitTest && areaBrushDevice.BrushDX != null)
				RenderTarget.FillRectangle(rect, areaBrushDevice.BrushDX);

			SharpDX.Direct2D1.Brush tmpBrush = IsInHitTest ? chartControl.SelectionBrush : outlineStroke.BrushDX;
			RenderTarget.DrawRectangle(rect, tmpBrush, outlineStroke.Width, outlineStroke.StrokeStyle);

			if (IsSelected)
			{
				tmpBrush = IsInHitTest ? chartControl.SelectionBrush : AnchorLineStroke.BrushDX;
				RenderTarget.DrawLine(startPoint.ToVector2(), endPoint.ToVector2(), tmpBrush, AnchorLineStroke.Width, AnchorLineStroke.StrokeStyle);
			}

			// Etiquetas de precio sobre el grafico
			if (!IsInHitTest && (ShowPrices || RangeMode != RegionPriceRangeMode.None))
			{
				float top		= (float) Math.Min(startPoint.Y, endPoint.Y);
				float bottom	= (float) Math.Max(startPoint.Y, endPoint.Y);
				DrawLabels(top, bottom, chartPanel);
			}
		}

		#endregion

		#region Etiquetas de precio sobre el grafico

		private Instrument GetInstrument()
		{
			return AttachedTo != null ? AttachedTo.Instrument : null;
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

		private void DrawLabels(float top, float bottom, ChartPanel chartPanel)
		{
			if (TextBrush == null || Font == null)
				return;

			float panelX = chartPanel.X;
			float panelY = chartPanel.Y;
			float panelW = chartPanel.W;
			float panelH = chartPanel.H;

			// Region completamente fuera del panel
			if (bottom < panelY || top > panelY + panelH)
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

						// Si el borde esta fuera de la pantalla, la etiqueta se pega al borde del panel.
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
				case RegionPriceHAlign.Left:	x = panelX + labelMargin;					break;
				case RegionPriceHAlign.Center:	x = panelX + (panelW - boxW) / 2f;			break;
				default:						x = panelX + panelW - boxW - labelMargin;	break;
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

	public static partial class Draw
	{
		private static DrawingTools.RegionHighlightYPrice RegionHighlightYPriceCore(NinjaScriptBase owner, string tag, bool isAutoScale,
			double startY, double endY, Brush brush, Brush areaBrush, int areaOpacity, bool isGlobal, string templateName)
		{
			if (owner == null)
				throw new ArgumentException("owner");

			if (string.IsNullOrWhiteSpace(tag))
				throw new ArgumentException(@"tag cant be null or empty", nameof(tag));

			if (isGlobal && tag[0] != GlobalDrawingToolManager.GlobalDrawingToolTagPrefix)
				tag = GlobalDrawingToolManager.GlobalDrawingToolTagPrefix + tag;

			if (DrawingTool.GetByTagOrNew(owner, typeof(DrawingTools.RegionHighlightYPrice), tag, templateName) is not DrawingTools.RegionHighlightYPrice region)
				return null;

			DrawingTool.SetDrawingToolCommonValues(region, tag, isAutoScale, owner, isGlobal);

			// just create on current bar
			ChartAnchor startAnchor	= DrawingTool.CreateChartAnchor(owner, 0, owner.Time[0], startY);
			ChartAnchor endAnchor	= DrawingTool.CreateChartAnchor(owner, 0, owner.Time[0], endY);
			startAnchor.CopyDataValues(region.StartAnchor);
			endAnchor.CopyDataValues(region.EndAnchor);

			// brushes can be null when using a templateName
			if (region.AreaBrush != null && areaBrush != null)
				region.AreaBrush = areaBrush.Clone();

			if (areaOpacity >= 0)
				region.AreaOpacity = areaOpacity;
			if (brush != null)
				region.OutlineStroke = new Stroke(brush);

			region.SetState(State.Active);
			return region;
		}

		/// <summary>
		/// Draws a region highlight y with price labels on a chart.
		/// </summary>
		/// <param name="owner">The hosting NinjaScript object which is calling the draw method</param>
		/// <param name="tag">A user defined unique id used to reference the draw object</param>
		/// <param name="startY">The starting y value coordinate where the draw object will be drawn</param>
		/// <param name="endY">The end y value coordinate where the draw object will terminate</param>
		/// <param name="brush">The brush used to color draw object</param>
		/// <returns></returns>
		public static RegionHighlightYPrice RegionHighlightYPrice(NinjaScriptBase owner, string tag, double startY, double endY, Brush brush)
			=> RegionHighlightYPriceCore(owner, tag, false, startY, endY, brush, Brushes.Goldenrod, 25, false, null);

		/// <summary>
		/// Draws a region highlight y with price labels on a chart.
		/// </summary>
		/// <param name="owner">The hosting NinjaScript object which is calling the draw method</param>
		/// <param name="tag">A user defined unique id used to reference the draw object</param>
		/// <param name="isAutoScale">Determines if the draw object will be included in the y-axis scale</param>
		/// <param name="startY">The starting y value coordinate where the draw object will be drawn</param>
		/// <param name="endY">The end y value coordinate where the draw object will terminate</param>
		/// <param name="brush">The brush used to color draw object</param>
		/// <param name="areaBrush">The brush used to color the fill region area of the draw object</param>
		/// <param name="areaOpacity"> Sets the level of transparency for the fill color. Valid values between 0 - 100. (0 = completely transparent, 100 = no opacity)</param>
		/// <returns></returns>
		public static RegionHighlightYPrice RegionHighlightYPrice(NinjaScriptBase owner, string tag, bool isAutoScale, double startY, double endY, Brush brush, Brush areaBrush, int areaOpacity)
			=> RegionHighlightYPriceCore(owner, tag, isAutoScale, startY, endY, brush, areaBrush, areaOpacity, false, null);

		/// <summary>
		/// Draws a region highlight y with price labels on a chart.
		/// </summary>
		/// <param name="owner">The hosting NinjaScript object which is calling the draw method</param>
		/// <param name="tag">A user defined unique id used to reference the draw object</param>
		/// <param name="startY">The starting y value coordinate where the draw object will be drawn</param>
		/// <param name="endY">The end y value coordinate where the draw object will terminate</param>
		/// <param name="isGlobal">Determines if the draw object will be global across all charts which match the instrument</param>
		/// <param name="templateName">The name of the drawing tool template the object will use to determine various visual properties</param>
		/// <returns></returns>
		public static RegionHighlightYPrice RegionHighlightYPrice(NinjaScriptBase owner, string tag, double startY, double endY, bool isGlobal, string templateName)
			=> RegionHighlightYPriceCore(owner, tag, false, startY, endY, null, null, -1, isGlobal, templateName);
	}
}
