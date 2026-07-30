using Autodesk.Revit.UI;

using System.Reflection;

namespace TrussPlacer
{
    public class App : IExternalApplication
    {
        public const string RibbonTab = "TrussPlacer";
        public const string RibbonPanel = "Фермы";

        public Result OnStartup(UIControlledApplication application)
        {
            application.CreateRibbonTab(RibbonTab);
            RibbonPanel panel = application.CreateRibbonPanel(RibbonTab, RibbonPanel);

            var buttonData = new PushButtonData(
                "TrussPlacer_PlaceTruss",
                "Расставить\nферму",
                Assembly.GetExecutingAssembly().Location,
                typeof(Commands.PlaceTrussCommand).FullName);

            buttonData.ToolTip = "Автоматическая расстановка фермы из выбранных семейств профилей";

            panel.AddItem(buttonData);

            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}
