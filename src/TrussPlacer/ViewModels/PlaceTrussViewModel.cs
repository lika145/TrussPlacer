using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

using Newtonsoft.Json;

using TrussPlacer.Models;
using TrussPlacer.Models.DTO;
using TrussPlacer.Services;

namespace TrussPlacer.ViewModels
{
    internal class PlaceTrussViewModel : ViewModelBase
    {
        private readonly UIDocument _uiDoc;
        private readonly Document _doc;
        private readonly TrussGeometryService _geometryService = new TrussGeometryService();
        private readonly FamilyCatalogService _catalogService = new FamilyCatalogService();
        private readonly TrussPlacementService _placementService = new TrussPlacementService();
        private readonly TrussPreviewHost _previewHost = new TrussPreviewHost();
        private readonly Dictionary<string, string> _familyOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _lastTrussJson;
        private Window _window;

        public List<ModelView<TrussChordForm>> ChordForms { get; }
        public List<ModelView<TriangularPitchKind>> TriangularPitches { get; }
        public List<ModelView<TrussWebKind>> WebKinds { get; }
        public List<ModelView<SlopeSide>> SlopeSides { get; }
        public List<ModelView<SlopeSide>> MonoHighSides { get; }
        public List<ModelView<PlacementMode>> PlacementModes { get; }
        public ObservableCollection<FamilySymbolItem> FramingSymbols { get; } = new ObservableCollection<FamilySymbolItem>();
        public ObservableCollection<FamilySymbolItem> ColumnSymbols { get; } = new ObservableCollection<FamilySymbolItem>();
        public ObservableCollection<LevelItem> Levels { get; } = new ObservableCollection<LevelItem>();

        private ModelView<TrussChordForm> _selectedChordForm;
        public ModelView<TrussChordForm> SelectedChordForm
        {
            get => _selectedChordForm;
            set
            {
                _selectedChordForm = value;
                OnPropertyChanged(nameof(SelectedChordForm));
                NotifyGeometryOptionVisibility();
                RebuildPreview();
            }
        }

        private ModelView<TriangularPitchKind> _selectedTriangularPitch;
        public ModelView<TriangularPitchKind> SelectedTriangularPitch
        {
            get => _selectedTriangularPitch;
            set
            {
                _selectedTriangularPitch = value;
                OnPropertyChanged(nameof(SelectedTriangularPitch));
                NotifyGeometryOptionVisibility();
                RebuildPreview();
            }
        }

        private ModelView<TrussWebKind> _selectedWebKind;
        public ModelView<TrussWebKind> SelectedWebKind
        {
            get => _selectedWebKind;
            set
            {
                _selectedWebKind = value;
                OnPropertyChanged(nameof(SelectedWebKind));
                OnPropertyChanged(nameof(ShowVerticalFamily));
                RebuildPreview();
            }
        }

        private ModelView<SlopeSide> _selectedMonoHighSide;
        public ModelView<SlopeSide> SelectedMonoHighSide
        {
            get => _selectedMonoHighSide;
            set
            {
                _selectedMonoHighSide = value;
                OnPropertyChanged(nameof(SelectedMonoHighSide));
                RebuildPreview();
            }
        }

        private string _spanMmText = "30000";
        public string SpanMmText
        {
            get => _spanMmText;
            set
            {
                _spanMmText = value;
                OnPropertyChanged(nameof(SpanMmText));
                RebuildPreview();
            }
        }

        private string _heightMmText = "3000";
        public string HeightMmText
        {
            get => _heightMmText;
            set
            {
                _heightMmText = value;
                OnPropertyChanged(nameof(HeightMmText));
                RebuildPreview();
            }
        }

        private string _pitchDegText = "15";
        public string PitchDegText
        {
            get => _pitchDegText;
            set
            {
                _pitchDegText = value;
                OnPropertyChanged(nameof(PitchDegText));
                RebuildPreview();
            }
        }

        private string _sidePostHeightMmText = "1500";
        public string SidePostHeightMmText
        {
            get => _sidePostHeightMmText;
            set
            {
                _sidePostHeightMmText = value;
                OnPropertyChanged(nameof(SidePostHeightMmText));
                RebuildPreview();
            }
        }

        private string _stepMmText = "3000";
        public string StepMmText
        {
            get => _stepMmText;
            set
            {
                _stepMmText = value;
                OnPropertyChanged(nameof(StepMmText));
                RebuildPreview();
            }
        }

        private string _orientationDegText = "0";
        public string OrientationDegText
        {
            get => _orientationDegText;
            set
            {
                _orientationDegText = value;
                OnPropertyChanged(nameof(OrientationDegText));
            }
        }

        private string _inclinationDegText = "0";
        public string InclinationDegText
        {
            get => _inclinationDegText;
            set
            {
                _inclinationDegText = value;
                OnPropertyChanged(nameof(InclinationDegText));
                RebuildPreview();
            }
        }

        private ModelView<SlopeSide> _selectedSlopeSide;
        public ModelView<SlopeSide> SelectedSlopeSide
        {
            get => _selectedSlopeSide;
            set
            {
                _selectedSlopeSide = value;
                OnPropertyChanged(nameof(SelectedSlopeSide));
                RebuildPreview();
            }
        }

        private ModelView<PlacementMode> _selectedPlacementMode;
        public ModelView<PlacementMode> SelectedPlacementMode
        {
            get => _selectedPlacementMode;
            set
            {
                _selectedPlacementMode = value;
                OnPropertyChanged(nameof(SelectedPlacementMode));
                IsFrameSectionExpanded = value != null && value.Model.IncludesColumns();
                OnPropertyChanged(nameof(ShowFrameOptions));
                OnPropertyChanged(nameof(ShowFrameGridOptions));
                RebuildPreview();
            }
        }

        private bool _isFrameSectionExpanded;
        public bool IsFrameSectionExpanded
        {
            get => _isFrameSectionExpanded;
            set
            {
                _isFrameSectionExpanded = value;
                OnPropertyChanged(nameof(IsFrameSectionExpanded));
            }
        }

        private string _columnHeightMmText = "6000";
        public string ColumnHeightMmText
        {
            get => _columnHeightMmText;
            set
            {
                _columnHeightMmText = value;
                OnPropertyChanged(nameof(ColumnHeightMmText));
                RebuildPreview();
            }
        }

        private string _frameStepMmText = "6000";
        public string FrameStepMmText
        {
            get => _frameStepMmText;
            set
            {
                _frameStepMmText = value;
                OnPropertyChanged(nameof(FrameStepMmText));
                RebuildPreview();
            }
        }

        private string _frameCountText = "4";
        public string FrameCountText
        {
            get => _frameCountText;
            set
            {
                _frameCountText = value;
                OnPropertyChanged(nameof(FrameCountText));
                RebuildPreview();
            }
        }

        private FamilySymbolItem _bottomChordSymbol;
        public FamilySymbolItem BottomChordSymbol
        {
            get => _bottomChordSymbol;
            set
            {
                _bottomChordSymbol = value;
                OnPropertyChanged(nameof(BottomChordSymbol));
            }
        }

        private FamilySymbolItem _topChordSymbol;
        public FamilySymbolItem TopChordSymbol
        {
            get => _topChordSymbol;
            set
            {
                _topChordSymbol = value;
                OnPropertyChanged(nameof(TopChordSymbol));
            }
        }

        private FamilySymbolItem _verticalSymbol;
        public FamilySymbolItem VerticalSymbol
        {
            get => _verticalSymbol;
            set
            {
                _verticalSymbol = value;
                OnPropertyChanged(nameof(VerticalSymbol));
            }
        }

        private FamilySymbolItem _diagonalSymbol;
        public FamilySymbolItem DiagonalSymbol
        {
            get => _diagonalSymbol;
            set
            {
                _diagonalSymbol = value;
                OnPropertyChanged(nameof(DiagonalSymbol));
            }
        }

        private FamilySymbolItem _columnSymbol;
        public FamilySymbolItem ColumnSymbol
        {
            get => _columnSymbol;
            set
            {
                _columnSymbol = value;
                OnPropertyChanged(nameof(ColumnSymbol));
            }
        }

        private LevelItem _selectedLevel;
        public LevelItem SelectedLevel
        {
            get => _selectedLevel;
            set
            {
                _selectedLevel = value;
                OnPropertyChanged(nameof(SelectedLevel));
            }
        }

        private Geometry _previewGeometry;
        public Geometry PreviewGeometry
        {
            get => _previewGeometry;
            set
            {
                _previewGeometry = value;
                OnPropertyChanged(nameof(PreviewGeometry));
            }
        }

        private string _statusText = "Задайте параметры фермы и выберите семейства несущих балок";
        public string StatusText
        {
            get => _statusText;
            set
            {
                _statusText = value;
                OnPropertyChanged(nameof(StatusText));
            }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
            }
        }

        public bool ShowFrameOptions
        {
            get
            {
                return SelectedPlacementMode != null && SelectedPlacementMode.Model.IncludesColumns();
            }
        }

        public bool ShowFrameGridOptions
        {
            get
            {
                return SelectedPlacementMode != null && SelectedPlacementMode.Model == PlacementMode.FrameGrid;
            }
        }

        public bool ShowTriangularOptions
        {
            get
            {
                return SelectedChordForm != null && SelectedChordForm.Model == TrussChordForm.Triangular;
            }
        }

        public bool ShowMonoHighSide
        {
            get
            {
                return SelectedChordForm != null &&
                    SelectedChordForm.Model == TrussChordForm.Triangular &&
                    SelectedTriangularPitch != null &&
                    SelectedTriangularPitch.Model == TriangularPitchKind.Mono;
            }
        }

        public bool ShowHeightField
        {
            get
            {
                return SelectedChordForm != null && SelectedChordForm.Model == TrussChordForm.Parallel;
            }
        }

        public bool ShowPitchField
        {
            get
            {
                return SelectedChordForm != null &&
                    (SelectedChordForm.Model == TrussChordForm.Triangular ||
                     SelectedChordForm.Model == TrussChordForm.Trapezoidal);
            }
        }

        public bool ShowSidePostField
        {
            get
            {
                return SelectedChordForm != null && SelectedChordForm.Model == TrussChordForm.Trapezoidal;
            }
        }

        public bool ShowVerticalFamily
        {
            get
            {
                if (SelectedWebKind != null && SelectedWebKind.Model.IncludesVerticals())
                    return true;

                if (SelectedChordForm != null && SelectedChordForm.Model == TrussChordForm.Trapezoidal)
                    return true;

                if (SelectedChordForm != null &&
                    SelectedChordForm.Model == TrussChordForm.Triangular &&
                    SelectedTriangularPitch != null &&
                    SelectedTriangularPitch.Model == TriangularPitchKind.Mono)
                    return true;

                return false;
            }
        }

        public RelayCommand RefreshPreviewCommand { get; }
        public RelayCommand Open3DPreviewCommand { get; }
        public RelayCommand PlaceCommand { get; }
        public RelayCommand CancelCommand { get; }

        public PlaceTrussViewModel(UIDocument uiDoc, Window window)
        {
            if (uiDoc == null)
                throw new ArgumentNullException(nameof(uiDoc));

            _uiDoc = uiDoc;
            _doc = uiDoc.Document;
            _window = window;

            ChordForms = new List<ModelView<TrussChordForm>>
            {
                new ModelView<TrussChordForm>(TrussChordForm.Parallel, TrussChordForm.Parallel.ToDisplayName()),
                new ModelView<TrussChordForm>(TrussChordForm.Triangular, TrussChordForm.Triangular.ToDisplayName()),
                new ModelView<TrussChordForm>(TrussChordForm.Trapezoidal, TrussChordForm.Trapezoidal.ToDisplayName()),
            };
            TriangularPitches = new List<ModelView<TriangularPitchKind>>
            {
                new ModelView<TriangularPitchKind>(TriangularPitchKind.Gable, TriangularPitchKind.Gable.ToDisplayName()),
                new ModelView<TriangularPitchKind>(TriangularPitchKind.Mono, TriangularPitchKind.Mono.ToDisplayName()),
            };
            WebKinds = new List<ModelView<TrussWebKind>>
            {
                new ModelView<TrussWebKind>(TrussWebKind.DiagonalsOnly, TrussWebKind.DiagonalsOnly.ToDisplayName()),
                new ModelView<TrussWebKind>(TrussWebKind.DiagonalsAndVerticals, TrussWebKind.DiagonalsAndVerticals.ToDisplayName()),
            };
            SlopeSides = new List<ModelView<SlopeSide>>
            {
                new ModelView<SlopeSide>(SlopeSide.Left, SlopeSide.Left.ToDisplayName()),
                new ModelView<SlopeSide>(SlopeSide.Right, SlopeSide.Right.ToDisplayName()),
            };
            MonoHighSides = new List<ModelView<SlopeSide>>
            {
                new ModelView<SlopeSide>(SlopeSide.Left, SlopeSide.Left.ToHighSideDisplayName()),
                new ModelView<SlopeSide>(SlopeSide.Right, SlopeSide.Right.ToHighSideDisplayName()),
            };
            PlacementModes = new List<ModelView<PlacementMode>>
            {
                new ModelView<PlacementMode>(PlacementMode.TrussOnly, PlacementMode.TrussOnly.ToDisplayName()),
                new ModelView<PlacementMode>(PlacementMode.SingleFrame, PlacementMode.SingleFrame.ToDisplayName()),
                new ModelView<PlacementMode>(PlacementMode.FrameGrid, PlacementMode.FrameGrid.ToDisplayName()),
            };

            _selectedChordForm = ChordForms.First(x => x.Model == TrussChordForm.Parallel);
            _selectedTriangularPitch = TriangularPitches.First(x => x.Model == TriangularPitchKind.Gable);
            _selectedWebKind = WebKinds.First(x => x.Model == TrussWebKind.DiagonalsAndVerticals);
            _selectedMonoHighSide = MonoHighSides.First(x => x.Model == SlopeSide.Right);
            _selectedSlopeSide = SlopeSides.First(x => x.Model == SlopeSide.Right);
            _selectedPlacementMode = PlacementModes.First(x => x.Model == PlacementMode.TrussOnly);

            RefreshPreviewCommand = new RelayCommand(obj => RebuildPreview());
            Open3DPreviewCommand = new RelayCommand(obj => Open3DPreview());
            PlaceCommand = new RelayCommand(obj => Place());
            CancelCommand = new RelayCommand(obj => Cancel());

            _previewHost.FamilyOverrideApplied = OnFamilyOverrideFromViewer;

            LoadCatalog();
            RebuildPreview();
        }

        private void NotifyGeometryOptionVisibility()
        {
            OnPropertyChanged(nameof(ShowTriangularOptions));
            OnPropertyChanged(nameof(ShowMonoHighSide));
            OnPropertyChanged(nameof(ShowHeightField));
            OnPropertyChanged(nameof(ShowPitchField));
            OnPropertyChanged(nameof(ShowSidePostField));
            OnPropertyChanged(nameof(ShowVerticalFamily));
        }

        private void LoadCatalog()
        {
            FramingSymbols.Clear();
            foreach (var item in _catalogService.GetStructuralFramingSymbols(_doc))
                FramingSymbols.Add(item);

            ColumnSymbols.Clear();
            foreach (var item in _catalogService.GetStructuralColumnSymbols(_doc))
                ColumnSymbols.Add(item);

            Levels.Clear();
            foreach (var level in _catalogService.GetLevels(_doc))
                Levels.Add(new LevelItem(level));

            BottomChordSymbol = FramingSymbols.FirstOrDefault();
            TopChordSymbol = FramingSymbols.FirstOrDefault();
            VerticalSymbol = FramingSymbols.FirstOrDefault();
            DiagonalSymbol = FramingSymbols.FirstOrDefault();
            ColumnSymbol = ColumnSymbols.FirstOrDefault();
            SelectedLevel = Levels.FirstOrDefault();

            if (FramingSymbols.Count == 0)
                StatusText = "В проекте нет семейств категории «Несущие балки»";
            else if (ColumnSymbols.Count == 0)
                StatusText = "Семейства колонн не найдены: режим рам будет недоступен";
        }

        private void Open3DPreview()
        {
            double span;
            double height;
            double pitch;
            double sidePost;
            double step;
            double inclination;
            double columnHeight;
            double frameStep;
            int frameCount;
            string error;

            if (!TryParseInputs(
                    out span,
                    out height,
                    out pitch,
                    out sidePost,
                    out step,
                    out _,
                    out inclination,
                    out columnHeight,
                    out frameStep,
                    out frameCount,
                    out error))
            {
                StatusText = error;
                return;
            }

            try
            {
                TrussGeometry geometry = BuildGeometry(span, height, pitch, sidePost, step, inclination);
                PublishSceneJson(geometry, columnHeight, frameCount, frameStep);
                _previewHost.Start();
                _previewHost.UpdateSceneJson(_lastTrussJson);

                Process.Start(new ProcessStartInfo(_previewHost.ViewerUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                StatusText = "Не удалось открыть 3D-просмотр: " + ex.Message;
            }
        }

        private void OnFamilyOverrideFromViewer(string elementId, string familyId)
        {
            var dispatcher = System.Windows.Application.Current != null
                ? System.Windows.Application.Current.Dispatcher
                : null;

            if (dispatcher != null && !dispatcher.CheckAccess())
                dispatcher.Invoke(() => ApplyFamilyOverrideFromViewer(elementId, familyId));
            else
                ApplyFamilyOverrideFromViewer(elementId, familyId);
        }

        private void ApplyFamilyOverrideFromViewer(string elementId, string familyId)
        {
            if (string.IsNullOrWhiteSpace(elementId))
                return;

            string effectiveFamilyId;
            if (string.IsNullOrWhiteSpace(familyId))
                effectiveFamilyId = ResolveDefaultFamilyIdForElement(elementId);
            else
                effectiveFamilyId = familyId;

            if (string.IsNullOrWhiteSpace(effectiveFamilyId))
                _familyOverrides.Remove(elementId);
            else
                _familyOverrides[elementId] = effectiveFamilyId;

            double span;
            double height;
            double pitch;
            double sidePost;
            double step;
            double inclination;
            double columnHeight;
            double frameStep;
            int frameCount;

            if (TryParseInputs(
                    out span,
                    out height,
                    out pitch,
                    out sidePost,
                    out step,
                    out _,
                    out inclination,
                    out columnHeight,
                    out frameStep,
                    out frameCount,
                    out _))
            {
                TrussGeometry geometry = BuildGeometry(span, height, pitch, sidePost, step, inclination);
                PublishSceneJson(geometry, columnHeight, frameCount, frameStep);
                if (_previewHost.IsRunning && _lastTrussJson != null)
                    _previewHost.UpdateSceneJson(_lastTrussJson);
            }

            if (string.IsNullOrWhiteSpace(familyId))
            {
                if (string.IsNullOrWhiteSpace(effectiveFamilyId))
                    StatusText = "Сброшено семейство для " + elementId;
                else
                    StatusText = "Зафиксировано семейство по умолчанию для " + elementId;
            }
            else
            {
                StatusText =
                    "Назначено семейство для " + elementId + " (всего изменеий: " + _familyOverrides.Count + ")";
            }
        }

        private string ResolveDefaultFamilyIdForElement(string elementId)
        {
            string json = _lastTrussJson;
            if (string.IsNullOrWhiteSpace(json))
                return null;

            TrussSceneDTO scene = JsonConvert.DeserializeObject<TrussSceneDTO>(json);
            if (scene == null || scene.Elements == null)
                return null;

            foreach (var el in scene.Elements)
            {
                if (el == null)
                    continue;

                if (!string.Equals(el.Id, elementId, StringComparison.Ordinal))
                    continue;

                string kind = el.Kind;

                if (kind == "BottomChord")
                {
                    if (BottomChordSymbol != null)
                        return BottomChordSymbol.Id;
                    return null;
                }

                if (kind == "TopChord")
                {
                    if (TopChordSymbol != null)
                        return TopChordSymbol.Id;
                    return null;
                }

                if (kind == "Vertical")
                {
                    if (ShowVerticalFamily && VerticalSymbol != null)
                        return VerticalSymbol.Id;
                    if (DiagonalSymbol != null)
                        return DiagonalSymbol.Id;
                    return null;
                }

                if (kind == "Diagonal")
                {
                    if (DiagonalSymbol != null)
                        return DiagonalSymbol.Id;
                    return null;
                }

                if (kind == "Column")
                {
                    if (ColumnSymbol != null)
                        return ColumnSymbol.Id;
                    return null;
                }

                return null;
            }

            return null;
        }

        public void ShutdownPreviewHost()
        {
            _previewHost.Dispose();
        }

        private void Place()
        {
            if (IsBusy)
                return;

            double span;
            double height;
            double pitch;
            double sidePost;
            double step;
            double orientation;
            double inclination;
            double columnHeight;
            double frameStep;
            int frameCount;
            string error;

            if (!TryParseInputs(
                    out span,
                    out height,
                    out pitch,
                    out sidePost,
                    out step,
                    out orientation,
                    out inclination,
                    out columnHeight,
                    out frameStep,
                    out frameCount,
                    out error))
            {
                StatusText = error;
                return;
            }

            if (SelectedLevel == null || SelectedLevel.Level == null)
            {
                StatusText = "Выберите уровень размещения";
                return;
            }

            FamilySymbol bottom = null;
            if (BottomChordSymbol != null)
                bottom = BottomChordSymbol.Tag as FamilySymbol;

            FamilySymbol top = null;
            if (TopChordSymbol != null)
                top = TopChordSymbol.Tag as FamilySymbol;

            FamilySymbol diagonal = null;
            if (DiagonalSymbol != null)
                diagonal = DiagonalSymbol.Tag as FamilySymbol;

            if (bottom == null || top == null || diagonal == null)
            {
                StatusText = "Выберите семейства для поясов и раскосов";
                return;
            }

            FamilySymbol vertical = diagonal;
            if (ShowVerticalFamily)
            {
                FamilySymbol vert = null;
                if (VerticalSymbol != null)
                    vert = VerticalSymbol.Tag as FamilySymbol;

                if (vert == null)
                {
                    StatusText = "Выберите семейство стоек";
                    return;
                }

                vertical = vert;
            }

            FamilySymbol column = null;
            if (SelectedPlacementMode.Model.IncludesColumns())
            {
                FamilySymbol col = null;
                if (ColumnSymbol != null)
                    col = ColumnSymbol.Tag as FamilySymbol;

                if (col == null)
                {
                    StatusText = "Выберите семейство колонн для рамы";
                    return;
                }

                column = col;
            }

            try
            {
                IsBusy = true;

                if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
                    StatusText = "Укажите точку начала первой рамы на плане…";
                else
                    StatusText = "Укажите точку начала на плане…";

                if (_window != null)
                    _window.Hide();

                string pickPrompt;
                if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
                    pickPrompt = "Укажите начальную точку первой рамы";
                else
                    pickPrompt = "Укажите начальную точку нижнего пояса / опоры";

                XYZ pick = _uiDoc.Selection.PickPoint(pickPrompt);

                TrussGeometry geometry = BuildGeometry(span, height, pitch, sidePost, step, inclination);

                PruneObsoleteOverrides(geometry, frameCount);

                var framingById = FramingSymbols
                    .Where(s => s.Tag is FamilySymbol)
                    .GroupBy(s => s.Id)
                    .ToDictionary(g => g.Key, g => (FamilySymbol)g.First().Tag);
                var columnsById = ColumnSymbols
                    .Where(s => s.Tag is FamilySymbol)
                    .GroupBy(s => s.Id)
                    .ToDictionary(g => g.Key, g => (FamilySymbol)g.First().Tag);

                var options = new FramePlacementOptions
                {
                    Mode = SelectedPlacementMode.Model,
                    OrientationDegrees = orientation,
                    ColumnHeightMm = columnHeight,
                    FrameStepMm = frameStep,
                    FrameCount = frameCount,
                    ColumnSymbol = column,
                    FamilyOverrides = new Dictionary<string, string>(_familyOverrides),
                    FramingSymbolsById = framingById,
                    ColumnSymbolsById = columnsById
                };

                var result = _placementService.Place(
                    _doc,
                    geometry,
                    SelectedLevel.Level,
                    pick,
                    options,
                    bottom,
                    top,
                    vertical,
                    diagonal);

                string overrideNote = string.Empty;
                if (_familyOverrides.Count > 0)
                    overrideNote = " (с изменениями семейств: " + _familyOverrides.Count + ")";

                string summary;
                if (result.Warnings.Count == 0)
                {
                    summary = "Готово: создано элементов — " + result.CreatedCount + overrideNote;
                }
                else
                {
                    summary = "Создано элементов — " + result.CreatedCount + overrideNote +
                        ". Предупреждения: " + string.Join("; ", result.Warnings);
                }

                TaskDialog.Show("TrussPlacer", summary);
                if (_window != null)
                    _window.Close();
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                StatusText = "Расстановка отменена";
                if (_window != null)
                    _window.Close();
            }
            catch (Exception ex)
            {
                StatusText = "Ошибка: " + ex.Message;
                TaskDialog.Show("TrussPlacer", ex.Message);
                if (_window != null)
                    _window.Close();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void Cancel()
        {
            if (_window != null)
                _window.Close();
        }

        private void RebuildPreview()
        {
            double span;
            double height;
            double pitch;
            double sidePost;
            double step;
            double orientation;
            double inclination;
            double columnHeight;
            double frameStep;
            int frameCount;

            if (!TryParseInputs(
                    out span,
                    out height,
                    out pitch,
                    out sidePost,
                    out step,
                    out orientation,
                    out inclination,
                    out columnHeight,
                    out frameStep,
                    out frameCount,
                    out _))
            {
                PreviewGeometry = null;
                return;
            }

            TrussGeometry geometry = BuildGeometry(span, height, pitch, sidePost, step, inclination);
            PublishSceneJson(geometry, columnHeight, frameCount, frameStep);
            if (_previewHost.IsRunning && _lastTrussJson != null)
                _previewHost.UpdateSceneJson(_lastTrussJson);

            PreviewGeometry = BuildPreviewPath(geometry, columnHeight, frameCount, frameStep);
        }

        private void PublishSceneJson(
            TrussGeometry geometry,
            double columnHeight,
            int frameCount,
            double frameStep)
        {
            var meta = new Dictionary<string, string>();
            meta["form"] = SelectedChordForm.Model.ToDisplayName();
            meta["web"] = SelectedWebKind.Model.ToDisplayName();
            meta["mode"] = SelectedPlacementMode.Model.ToDisplayName();

            if (SelectedChordForm.Model == TrussChordForm.Triangular)
            {
                meta["pitch"] = SelectedTriangularPitch.Model.ToDisplayName();
                if (SelectedTriangularPitch.Model == TriangularPitchKind.Mono)
                    meta["highSide"] = SelectedMonoHighSide.Model.ToHighSideDisplayName();
            }

            PruneObsoleteOverrides(geometry, frameCount);

            string bottomId = null;
            if (BottomChordSymbol != null)
                bottomId = BottomChordSymbol.Id;

            string topId = null;
            if (TopChordSymbol != null)
                topId = TopChordSymbol.Id;

            string verticalId = null;
            if (VerticalSymbol != null)
                verticalId = VerticalSymbol.Id;
            else if (DiagonalSymbol != null)
                verticalId = DiagonalSymbol.Id;

            string diagonalId = null;
            if (DiagonalSymbol != null)
                diagonalId = DiagonalSymbol.Id;

            string columnId = null;
            if (ColumnSymbol != null)
                columnId = ColumnSymbol.Id;

            _lastTrussJson = TrussSceneJsonBuilder.Build(
                geometry,
                SelectedPlacementMode.Model,
                columnHeight,
                frameCount,
                frameStep,
                DescribeScheme(),
                meta,
                bottomId,
                topId,
                verticalId,
                diagonalId,
                columnId,
                FramingSymbols,
                ColumnSymbols,
                _familyOverrides);
        }

        private void PruneObsoleteOverrides(TrussGeometry geometry, int frameCount)
        {
            int frames = 1;
            if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
                frames = Math.Max(1, frameCount);

            int supports = geometry.GetSupportPoints().Count;
            var valid = new HashSet<string>(StringComparer.Ordinal);

            for (int f = 0; f < frames; f++)
            {
                for (int mi = 0; mi < geometry.Members.Count; mi++)
                    valid.Add("f" + f + "-m" + mi);

                if (SelectedPlacementMode.Model.IncludesColumns())
                {
                    for (int ci = 0; ci < supports; ci++)
                        valid.Add("f" + f + "-c" + ci);
                }
            }

            var stale = _familyOverrides.Keys.Where(k => !valid.Contains(k)).ToList();
            foreach (var key in stale)
                _familyOverrides.Remove(key);
        }

        private TrussGeometry BuildGeometry(
            double span,
            double height,
            double pitch,
            double sidePost,
            double step,
            double inclination)
        {
            return _geometryService.Build(
                SelectedChordForm.Model,
                SelectedWebKind.Model,
                span,
                height,
                step,
                inclination,
                SelectedSlopeSide.Model,
                SelectedTriangularPitch.Model,
                SelectedMonoHighSide.Model,
                pitch,
                sidePost);
        }

        private string DescribeScheme()
        {
            string form = SelectedChordForm.Model.ToDisplayName();
            if (SelectedChordForm.Model == TrussChordForm.Triangular)
            {
                form += " (" + SelectedTriangularPitch.Model.ToDisplayName();
                if (SelectedTriangularPitch.Model == TriangularPitchKind.Mono)
                    form += ", " + SelectedMonoHighSide.Model.ToHighSideDisplayName().ToLowerInvariant();
                form += ")";
            }

            return form + ", " + SelectedWebKind.Model.ToDisplayName().ToLowerInvariant();
        }

        private Geometry BuildPreviewPath(
            TrussGeometry geometry,
            double columnHeightMm,
            int frameCount,
            double frameStepMm)
        {
            const double pad = 24;
            const double width = 520;
            const double heightPx = 200;

            bool includeColumns = SelectedPlacementMode.Model.IncludesColumns();
            int frames = 1;
            if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
                frames = Math.Max(1, frameCount);

            double depthPx = 0.0;
            if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
                depthPx = 14.0;

            double lift = 0;
            if (includeColumns)
                lift = columnHeightMm;

            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;

            for (int f = 0; f < frames; f++)
            {
                double dx = f * depthPx;
                double dy = f * depthPx * 0.35;

                if (includeColumns)
                {
                    foreach (var s in geometry.GetSupportPoints())
                    {
                        AccBounds(s.X + dx, 0 + dy, ref minX, ref maxX, ref minY, ref maxY);
                        AccBounds(s.X + dx, lift + s.Y + dy, ref minX, ref maxX, ref minY, ref maxY);
                    }
                }

                foreach (var m in geometry.Members)
                {
                    AccBounds(m.Start.X + dx, m.Start.Y + lift + dy, ref minX, ref maxX, ref minY, ref maxY);
                    AccBounds(m.End.X + dx, m.End.Y + lift + dy, ref minX, ref maxX, ref minY, ref maxY);
                }
            }

            if (minX > maxX)
            {
                minX = 0;
                maxX = geometry.SpanMm;
                minY = 0;
                maxY = geometry.HeightMm;
            }

            double w = Math.Max(maxX - minX, 1);
            double h = Math.Max(maxY - minY, 1);
            double scale = Math.Min((width - 2 * pad) / w, (heightPx - 2 * pad) / h);
            double offsetX = (width - w * scale) / 2.0;
            double offsetY = (heightPx - h * scale) / 2.0;

            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int f = 0; f < frames; f++)
            {
                double dx;
                if (frameStepMm > 0)
                    dx = f * Math.Min(depthPx, 18);
                else
                    dx = f * depthPx;

                double dy = f * depthPx * 0.35;

                if (includeColumns)
                {
                    foreach (var s in geometry.GetSupportPoints())
                    {
                        group.Children.Add(new LineGeometry(
                            MapPoint(s.X + dx, 0 + dy, minX, maxY, scale, offsetX, offsetY),
                            MapPoint(s.X + dx, lift + s.Y + dy, minX, maxY, scale, offsetX, offsetY)));
                    }
                }

                foreach (var m in geometry.Members)
                {
                    group.Children.Add(new LineGeometry(
                        MapPoint(m.Start.X + dx, m.Start.Y + lift + dy, minX, maxY, scale, offsetX, offsetY),
                        MapPoint(m.End.X + dx, m.End.Y + lift + dy, minX, maxY, scale, offsetX, offsetY)));
                }
            }

            group.Freeze();
            return group;
        }

        private static void AccBounds(
            double x,
            double y,
            ref double minX,
            ref double maxX,
            ref double minY,
            ref double maxY)
        {
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }

        private static System.Windows.Point MapPoint(
            double x,
            double y,
            double minX,
            double maxY,
            double scale,
            double offsetX,
            double offsetY)
        {
            return new System.Windows.Point(
                offsetX + (x - minX) * scale,
                offsetY + (maxY - y) * scale);
        }

        private bool TryParseInputs(
            out double span,
            out double height,
            out double pitch,
            out double sidePost,
            out double step,
            out double orientation,
            out double inclination,
            out double columnHeight,
            out double frameStep,
            out int frameCount,
            out string error)
        {
            span = 0;
            height = 0;
            pitch = 0;
            sidePost = 0;
            step = 0;
            orientation = 0;
            inclination = 0;
            columnHeight = 0;
            frameStep = 0;
            frameCount = 1;
            error = string.Empty;
            CultureInfo culture = CultureInfo.CurrentCulture;

            if (!TryParseDouble(SpanMmText, culture, out span))
            {
                error = "Некорректный пролёт.";
                return false;
            }

            if (!TryParseDouble(StepMmText, culture, out step))
            {
                error = "Некорректный шаг панели.";
                return false;
            }

            if (!TryParseDouble(OrientationDegText, culture, out orientation))
            {
                error = "Некорректный угол в плане.";
                return false;
            }

            if (!TryParseDouble(InclinationDegText, culture, out inclination))
            {
                error = "Некорректный угол наклона.";
                return false;
            }

            if (span < 1000 || step < 500)
            {
                error = "Минимумы: пролёт ≥ 1000 мм, шаг ≥ 500 мм.";
                return false;
            }

            if (ShowHeightField)
            {
                if (!TryParseDouble(HeightMmText, culture, out height) || height < 500)
                {
                    error = "Высота фермы: число ≥ 500 мм.";
                    return false;
                }
            }

            if (ShowPitchField)
            {
                if (!TryParseDouble(PitchDegText, culture, out pitch) || pitch <= 0 || pitch >= 80)
                {
                    error = "Угол ската: от 0° до 80°";
                    return false;
                }
            }

            if (ShowSidePostField)
            {
                if (!TryParseDouble(SidePostHeightMmText, culture, out sidePost) || sidePost < 200)
                {
                    error = "Высота боковой стойки: число ≥ 200 мм";
                    return false;
                }
            }

            if (inclination < 0 || inclination >= 80)
            {
                error = "Угол наклона к горизонту: от 0° до 80°";
                return false;
            }

            orientation %= 360;
            if (orientation < 0)
                orientation += 360;

            if (SelectedPlacementMode.Model.IncludesColumns())
            {
                if (!TryParseDouble(ColumnHeightMmText, culture, out columnHeight) || columnHeight < 500)
                {
                    error = "Высота колонн: число ≥ 500 мм";
                    return false;
                }
            }

            if (SelectedPlacementMode.Model == PlacementMode.FrameGrid)
            {
                if (!TryParseDouble(FrameStepMmText, culture, out frameStep) || frameStep < 500)
                {
                    error = "Шаг рам: число ≥ 500 мм";
                    return false;
                }

                if (!int.TryParse(FrameCountText.Trim(), NumberStyles.Integer, culture, out frameCount) ||
                    frameCount < 2 || frameCount > 50)
                {
                    error = "Число рам: целое от 2 до 50";
                    return false;
                }
            }
            else
            {
                frameCount = 1;
                frameStep = 0;
            }

            return true;
        }

        private static bool TryParseDouble(string text, CultureInfo culture, out double value)
        {
            if (double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return true;

            return double.TryParse(text, NumberStyles.Float, culture, out value);
        }
    }
}
