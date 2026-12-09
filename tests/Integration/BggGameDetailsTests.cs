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
    public void BGGs_mechanisms_and_description_are_read_as_plain_text()
    {
        var data = BggGameReference.ParseThing(XDocument.Parse(Thing))!;

        Assert.Equal(["Engine Building", "Hand Management"], data.Mechanisms);
        Assert.Equal("Attract birds & build\nan engine fast.", data.Description);
    }
}
