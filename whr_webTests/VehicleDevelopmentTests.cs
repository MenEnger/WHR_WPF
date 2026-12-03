using AngleSharp.Html.Dom;
using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class VehicleDevelopmentTests
{
    [TestMethod]
    public void UnlockingMechanicalTiltResetsThePreviouslySelectedPendulum()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { SteamYear = 1970, genkaiJoki = 120, isDevelopedCarTiltPendulum = true };
        var panel = ui.Render<VehicleDevelopment>(parameters => parameters.Add(view => view.Game, game));
        panel.Find("#new-vehicle-tilt").Change(nameof(CarTiltEnum.Pendulum));

        game.isDevelopedMachineTilt = true;
        panel.Render(parameters => parameters.Add(view => view.Game, game));

        Assert.IsFalse(panel.FindAll("#new-vehicle-tilt option[value=Pendulum]").Any());
        Assert.AreEqual(nameof(CarTiltEnum.None), ((IHtmlSelectElement)panel.Find("#new-vehicle-tilt")).Value);
        Assert.IsFalse(panel.Find(".vehicle-form button.primary").HasAttribute("disabled"));
    }
}
