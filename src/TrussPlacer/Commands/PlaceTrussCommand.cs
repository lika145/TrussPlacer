using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

using System;
using System.Windows.Interop;

using TrussPlacer.ViewModels;
using TrussPlacer.Views;

namespace TrussPlacer.Commands
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class PlaceTrussCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIDocument uiDoc = commandData.Application.ActiveUIDocument;
                if (uiDoc == null)
                {
                    message = "Нет активного документа Revit.";
                    return Result.Failed;
                }

                var view = new PlaceTrussView();
                view.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen;

                var handle = commandData.Application.MainWindowHandle;
                if (handle != IntPtr.Zero)
                    new WindowInteropHelper(view).Owner = handle;

                var context = new PlaceTrussViewModel(uiDoc, view);
                view.DataContext = context;
                view.Closed += (s, e) => context.ShutdownPreviewHost();
                view.ShowDialog();

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
