using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CAM_Calculate
{
    public partial class MainWindow : Window
    {
        private const double RevTimeAtFullSpeedSec = 1.895;
        private const double DegreesPerRevolution = 360.0;
        private const double DegreesPerJointCycle = 90.0;

        private VoltageStep dragStep;
        private Point dragStartPoint;
        private bool dragActive;

        public ObservableCollection<VoltageStep> Steps { get; } = new ObservableCollection<VoltageStep>();

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            Steps.CollectionChanged += Steps_CollectionChanged;
            DiameterBox.TextChanged += (s, e) => UpdateResults();
            SpeedBox.TextChanged += (s, e) => UpdateResults();
            StepsList.PreviewMouseMove += StepsList_PreviewMouseMove;
            StepsList.PreviewMouseLeftButtonUp += StepsList_PreviewMouseLeftButtonUp;
            RenumberSteps();
            RedrawChart();
            UpdateResults();

            Deactivated += (s, e) => CloseStepMenu();

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && AddStepPopup.IsOpen)
                {
                    CloseStepMenu();
                    e.Handled = true;
                }
            };
        }

        private void Steps_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
                foreach (VoltageStep step in e.NewItems)
                    step.PropertyChanged += Step_PropertyChanged;
            if (e.OldItems != null)
                foreach (VoltageStep step in e.OldItems)
                    step.PropertyChanged -= Step_PropertyChanged;
            RenumberSteps();
            RedrawChart();
            UpdateResults();
        }

        private void Step_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(VoltageStep.TimeText) || e.PropertyName == nameof(VoltageStep.PowerText))
            {
                RedrawChart();
                UpdateResults();
            }
        }

        private void RenumberSteps()
        {
            for (int i = 0; i < Steps.Count; i++)
                Steps[i].Index = i + 1;

            StepsEmptyHint.Visibility = Steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StepsCountText.Text = Steps.Count == 0 ? "Пока нет шагов" : $"Шагов: {Steps.Count}";
        }

        private void StepHandle_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;
            if (!(sender is FrameworkElement fe) || !(fe.DataContext is VoltageStep step))
                return;
            if (Steps.Count < 2)
                return;

            dragStep = step;
            dragStartPoint = e.GetPosition(StepsList);
            dragActive = false;
            StepsList.CaptureMouse();
            e.Handled = true;
        }

        private void StepsList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (dragStep == null)
                return;
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                EndStepDrag();
                return;
            }

            Point pos = e.GetPosition(StepsList);
            if (!dragActive)
            {
                if (Math.Abs(pos.Y - dragStartPoint.Y) < 5 && Math.Abs(pos.X - dragStartPoint.X) < 5)
                    return;
                dragActive = true;
            }

            AutoScrollDuringDrag(pos);

            int currentIndex = Steps.IndexOf(dragStep);
            int targetIndex = GetNearestStepIndex(pos.Y);
            if (targetIndex >= 0 && targetIndex != currentIndex)
                Steps.Move(currentIndex, targetIndex);

            e.Handled = true;
        }

        private void StepsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (dragStep != null)
                EndStepDrag();
        }

        private void EndStepDrag()
        {
            dragStep = null;
            dragActive = false;
            if (StepsList.IsMouseCaptured)
                StepsList.ReleaseMouseCapture();
        }

        private int GetNearestStepIndex(double y)
        {
            int nearest = -1;
            double best = double.MaxValue;
            for (int i = 0; i < StepsList.Items.Count; i++)
            {
                if (!(StepsList.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement container))
                    continue;
                Point center = container.TransformToVisual(StepsList).Transform(new Point(container.ActualWidth / 2, container.ActualHeight / 2));
                double dist = Math.Abs(center.Y - y);
                if (dist < best)
                {
                    best = dist;
                    nearest = i;
                }
            }
            return nearest;
        }

        private void AutoScrollDuringDrag(Point pos)
        {
            double h = StepsScroll.ActualHeight;
            double offset = StepsScroll.VerticalOffset;
            if (pos.Y < 24 && offset > 0)
                StepsScroll.ScrollToVerticalOffset(offset - 6);
            else if (pos.Y > h - 24 && offset < StepsScroll.ScrollableHeight)
                StepsScroll.ScrollToVerticalOffset(offset + 6);
        }

        private void UpdateResults()
        {
            double d = ParseStepValue(DiameterBox.Text);
            double v = ParseStepValue(SpeedBox.Text);

            double? percent = null;
            if (d > 0 && v > 0)
            {
                double revTimeSec = Math.Round(Math.PI * d / v, 3);
                if (revTimeSec > 0)
                    percent = Math.Floor(RevTimeAtFullSpeedSec / revTimeSec * 100.0);
            }

            SpeedPercentText.Text = percent is > 0 ? $"{FormatNumber(percent.Value)} %" : "—";

            double? revPulseMs = null;
            if (percent is > 0)
                revPulseMs = Math.Round(RevTimeAtFullSpeedSec / (percent.Value / 100.0) * 1000.0, MidpointRounding.AwayFromZero);
            RevPulseText.Text = revPulseMs.HasValue ? $"{FormatNumber(revPulseMs.Value)} мс" : "—";

            double programTimeMs = 0;
            foreach (VoltageStep step in Steps)
                programTimeMs += ParseStepValue(step.TimeText);
            ProgramTimeText.Text = Steps.Count > 0 ? $"{FormatNumber(programTimeMs)} мс" : "—";

            double? cycles = null;
            if (revPulseMs is > 0 && programTimeMs > 0)
                cycles = Math.Ceiling(programTimeMs / revPulseMs.Value * DegreesPerRevolution / DegreesPerJointCycle);

            CyclesText.Text = cycles.HasValue ? ((int)cycles.Value).ToString(CultureInfo.InvariantCulture) : "—";
        }

        private static double ParseStepValue(string text)
        {
            if (double.TryParse((text ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0)
                return v;
            return 0;
        }

        private static string FormatNumber(double v)
        {
            double rounded = Math.Round(v, 1);
            if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
                return ((int)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture);
            return rounded.ToString("0.#", CultureInfo.InvariantCulture);
        }

        private void ChartArea_SizeChanged(object sender, SizeChangedEventArgs e) => RedrawChart();

        private void BuildChartData(List<double> times, List<double> levels, ref double maxLevel)
        {
            double t = 0, level = 0;
            bool started = false;

            foreach (VoltageStep step in Steps)
            {
                double duration = ParseStepValue(step.TimeText);

                if (step.Type == VoltageStepType.Wait)
                {
                    t += duration;
                    if (started)
                    {
                        times.Add(t);
                        levels.Add(level);
                    }
                    continue;
                }

                if (!started)
                {
                    times.Add(t);
                    levels.Add(level);
                    started = true;
                }

                t += duration;
                level = ParseStepValue(step.PowerText);
                if (level > maxLevel)
                    maxLevel = level;
                times.Add(t);
                levels.Add(level);
            }
        }

        private void RedrawChart()
        {
            ChartCanvas.Children.Clear();

            var times = new List<double>();
            var levels = new List<double>();
            double maxLevel = 0;
            BuildChartData(times, levels, ref maxLevel);

            bool hasData = times.Count >= 2 && times[times.Count - 1] > 0;
            ChartEmptyHint.Visibility = hasData ? Visibility.Collapsed : Visibility.Visible;
            if (!hasData)
                return;

            double cw = ChartCanvas.ActualWidth;
            double ch = ChartCanvas.ActualHeight;
            if (cw < 40 || ch < 40)
                return;

            double padL = 58, padR = 14, padT = 12, padB = 32;
            double plotW = cw - padL - padR;
            double plotH = ch - padT - padB;
            if (plotW < 10 || plotH < 10)
                return;

            double plotLeft = padL, plotTop = padT;
            double xMax = times[times.Count - 1] * 1.02;
            double yMax = maxLevel > 0 ? maxLevel * 1.08 : 1;

            double mapX(double v) => plotLeft + v / xMax * plotW;
            double mapY(double v) => plotTop + plotH - v / yMax * plotH;

            var gridBrush = MakeBrush("#E9EBEF");
            var axisBrush = MakeBrush("#C8CDD6");
            var textBrush = MakeBrush("#8A919D");
            var lineBrush = MakeBrush("#2F6FED");

            double xStep = NiceStep(xMax, 6);
            AddLabel("0", plotLeft - 32, plotTop + plotH + 9, 64, TextAlignment.Center, textBrush);
            for (double v = xStep; v <= xMax + 1e-9; v += xStep)
            {
                double x = mapX(v);
                AddLine(x, plotTop, x, plotTop + plotH, gridBrush);
                AddLabel(FormatTick(v), x - 32, plotTop + plotH + 9, 64, TextAlignment.Center, textBrush);
            }

            double yStep = NiceStep(yMax, 5);
            AddLabel("0", 6, mapY(0) - 8, padL - 14, TextAlignment.Right, textBrush);
            for (double v = yStep; v <= yMax + 1e-9; v += yStep)
            {
                double y = mapY(v);
                AddLine(plotLeft, y, plotLeft + plotW, y, gridBrush);
                AddLabel(FormatTick(v), 6, y - 8, padL - 14, TextAlignment.Right, textBrush);
            }

            AddLine(plotLeft, plotTop, plotLeft, plotTop + plotH, axisBrush);
            AddLine(plotLeft, plotTop + plotH, plotLeft + plotW, plotTop + plotH, axisBrush);

            var poly = new Polyline
            {
                Stroke = lineBrush,
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            for (int i = 0; i < times.Count; i++)
                poly.Points.Add(new Point(mapX(times[i]), mapY(levels[i])));
            ChartCanvas.Children.Add(poly);

            for (int i = 0; i < times.Count; i++)
            {
                var dot = new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Fill = lineBrush,
                    Stroke = Brushes.White,
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(dot, mapX(times[i]) - 3.5);
                Canvas.SetTop(dot, mapY(levels[i]) - 3.5);
                ChartCanvas.Children.Add(dot);
            }
        }

        private static Brush MakeBrush(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void AddLine(double x1, double y1, double x2, double y2, Brush brush)
        {
            ChartCanvas.Children.Add(new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = brush,
                StrokeThickness = 1
            });
        }

        private void AddLabel(string text, double x, double y, double width, TextAlignment align, Brush brush)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = brush,
                Width = width,
                TextAlignment = align
            };
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            ChartCanvas.Children.Add(tb);
        }

        private static double NiceStep(double range, int targetCount)
        {
            if (range <= 0)
                return 1;
            double raw = range / targetCount;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double norm = raw / mag;
            double step = norm < 1.5 ? 1 : norm < 3.5 ? 2 : norm < 7.5 ? 5 : 10;
            return step * mag;
        }

        private static string FormatTick(double v)
        {
            if (v >= 1000)
                return v.ToString("0,#", CultureInfo.InvariantCulture).Replace(',', ' ');
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void AddStepButton_Click(object sender, RoutedEventArgs e)
        {
            AddStepPopup.IsOpen = !AddStepPopup.IsOpen;
            SyncStepMenuButton();
        }

        private void AddSpt_Click(object sender, RoutedEventArgs e) => AddStep(VoltageStepType.Spt);

        private void AddWait_Click(object sender, RoutedEventArgs e) => AddStep(VoltageStepType.Wait);

        private void AddStep(VoltageStepType type)
        {
            Steps.Add(new VoltageStep(type));
            CloseStepMenu();
            Dispatcher.InvokeAsync(() => StepsScroll.ScrollToEnd());
        }

        private void RemoveStep_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is VoltageStep step)
                Steps.Remove(step);
        }

        private void CloseStepMenu()
        {
            AddStepPopup.IsOpen = false;
            SyncStepMenuButton();
        }

        private void SyncStepMenuButton() => AddStepButton.IsChecked = AddStepPopup.IsOpen;

        private void RootGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!AddStepPopup.IsOpen || AddStepButton.IsMouseOver)
                return;

            CloseStepMenu();
        }

        private void Numeric_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            foreach (char c in e.Text)
            {
                if (!char.IsDigit(c) && c != ',' && c != '.')
                {
                    e.Handled = true;
                    return;
                }
            }
        }
    }
}