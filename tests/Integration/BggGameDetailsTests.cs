using System.Xml.Linq;
using GameKnights.Games.Reference.Bgg;

namespace GameKnights.Tests.Integration;

/// <summary>FR-013: the BGG adapter reads each game's mechanisms and description.</summary>
public class BggGameDetailsTests
{
    private const string Thing = """
        <items><item type="boardgame" id="266192">
          <name type="primary" value="Wingspan" />
          <description>Attract birds &amp;amp; build&amp;#10;an engine &lt;b&gt;fast&lt;/b&gt;.</description>
          <minplayers value="1" /><maxplayers value="5" /><playingtime value="70" />
          <link type="boardgamemechanic" id="2041" value="Engine Building" />
          <link type="boardgamemechanic" id="2040" value="Hand Management" />
          <link type="boardgamecategory" id="1089" value="Animals" />
        </item></items>
        """;

    [Fact]
    public void Search_marks_expansions_and_accessories_as_add_ons_even_when_BGG_also_lists_them_as_games()
    {
        var hits = BggGameReference.ParseSearch(XDocument.Parse("""
            <items>
              <item type="boardgame" id="295947"><name type="primary" value="Cascadia" /></item>
              <item type="boardgame" id="385318"><name type="primary" value="Cascadia: Landmarks" /></item>
              <item type="boardgameexpansion" id="385318"><name type="primary" value="Cascadia: Landmarks" /></item>
              <item type="boardgame" id="343277"><name type="primary" value="Cascadia: Kickstarter Promo Cards" /></item>
              <item type="boardgameaccessory" id="343277"><name type="primary" value="Cascadia: Kickstarter Promo Cards" /></item>
            </items>
            """));
        Assert.Equal(["Cascadia"], hits.Where(h => !h.AddOn).Select(h => h.Name));
        Assert.Equal(2, hits.Count(h => h.AddOn));
        Assert.True(BggGameReference.ParseThing(XDocument.Parse("""<items><item type="boardgameexpansion" id="385318"><name type="primary" value="Cascadia: Landmarks" /></item></items>"""))!.AddOn);
    }

    [Fact]
    public void BGGs_mechanisms_and_description_are_read_as_plain_text()
    {
        var data = BggGameReference.ParseThing(XDocument.Parse(Thing))!;

        Assert.Equal(["Engine Building", "Hand Management"], data.Mechanisms);
        Assert.Equal("Attract birds & build\nan engine fast.", data.Description);
    }
}
