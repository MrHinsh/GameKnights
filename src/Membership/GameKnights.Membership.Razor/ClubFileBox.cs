using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace GameKnights.Membership.Razor;

/// <summary>
/// The file box on Import: an InputFile that says when it is wired up. InputFile listens for a chosen
/// file only once its own first render has set up its script; OnReady fires after that, so the page can
/// say it is live without losing a file chosen straight away.
/// </summary>
public sealed class ClubFileBox : InputFile
{
    [Parameter] public EventCallback OnReady { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (firstRender)
        {
            await OnReady.InvokeAsync();
        }
    }
}