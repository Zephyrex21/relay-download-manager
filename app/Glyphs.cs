using System.Collections.Generic;
namespace Relay {
public partial class Desktop {
    // Relay line icons. Geometry uses a 24 by 24 view box.
    static readonly Dictionary<string,string[]> glyphs=CreateIcons();
    static Dictionary<string,string[]> CreateIcons(){
        var set=new Dictionary<string,string[]>();
        System.Action<string,string> icon=(names,path)=>{
            foreach(var key in names.Split('|'))set.Add(key,new[]{path,""});
        };
        const string bezel="M12 2.8 A9.2 9.2 0 1 1 11.99 2.8 Z ";
        const string sheet="M14 2.5 H7 Q4.5 2.5 4.5 5 V19 Q4.5 21.5 7 21.5 H17 Q19.5 21.5 19.5 19 V8 L14 2.5 V7 Q14 8 15 8 H19 ";
        const string frame="M6 4H18 Q21 4 21 7V17Q21 20 18 20 H6Q3 20 3 17V7Q3 4 6 4Z ";
        icon("download|All downloads","M12 2V15 M6 9L12 15L18 9 M3 15V18Q3 21 6 21H18Q21 21 21 18V15");
        icon("book","M12 6 Q7 2 2 4 V19 Q7 17 12 21 Q17 17 22 19 V4 Q17 2 12 6 V21 M5 8 L9 9 M15 9 L19 8");
        icon("upload","M12 16V3M6 9L12 3L18 9M3 16V19Q3 21 5 21H19Q21 21 21 19V16");
        icon("arrow-down","M12 3V21M5 14L12 21L19 14");
        icon("arrow-up","M12 21V3M5 10L12 3L19 10");
        icon("arrow|arrow-right","M3 12H21M14 5L21 12L14 19");
        icon("chevron-down","M6 9L12 15L18 9");
        icon("chevron-right","M9 6L15 12L9 18");
        icon("plus|add-url","M4 12H20M12 4V20");
        icon("close","M5 5L19 19M5 19L19 5");
        icon("play|resume","M7 4.5Q7 3 8.6 4L20 11Q21.5 12 20 13L8.6 20Q7 21 7 19.5Z");
        icon("pause","M8 4V20M16 4V20");
        icon("finished|Completed",bezel+"M7.5 12L10.5 15.4L16.8 8.7");
        icon("check","M4 12L9.6 17.6L20 6.8");
        icon("status-paused|Paused",bezel+"M9.5 8.5V15.5 M14.5 8.5V15.5");
        icon("status-error|Failed",bezel+"M12 6.8V13.1M12 16.6v.45");
        icon("info",bezel+"M10 11H12V16H14 M12 7v.3");
        icon("clock|Scheduled",bezel+"M12 6.6V12L16 14.4");
        icon("history|restore","M3 9 A9 9 0 1 1 4 17M3 3.6V9H8.4M12 7V12L16 15");
        icon("bolt","M14 2L4 14H11L10 22L20 10H13Z");
        icon("speed-limiter","M4.6 19A10 10 0 1 1 19.4 19H4.6ZM10.5 15.5L17 8 M6 11L7 12 M11 7V8");
        icon("stats","M3 21H21 M5 16V10 M12 16V3 M19 16V7");
        icon("activity|Active","M2 12H6L9 4L14 20L17.5 12H22");
        icon("settings|Settings","M9 4L10 2H14L15 4.5L17 5.8L19.5 5.6L21.5 9L20 11V13L21.5 15L19.5 18.4L17 18.2L15 19.5L14 22H10L9 19.5L7 18.2L4.5 18.4L2.5 15L4 13V11L2.5 9L4.5 5.6L7 5.8Z M12 8.5A3.5 3.5 0 1 1 11.99 8.5Z");
        icon("queue|list","M8 5H21M8 12H21M8 19H21M3 5h.5M3 12h.5M3 19h.5");
        icon("batch","M2 7L12 2L22 7L12 12Z M2 12L12 17L22 12M2 17L12 22L22 17");
        icon("tag","M3 4Q3 3 4 3H12L22 13L13 22L3 12Z M8 7A1 1 0 1 1 7.99 7Z");
        icon("globe",bezel+"M2.8 12H21.2M12 3Q4.6 12 12 21Q19.4 12 12 3Z");
        icon("proxy","M2 7H8V13H2Z M16 11H22V17H16Z M8 10H12V14H16");
        icon("lock","M5 10H19V21H5Z M8 10V7A4 4 0 1 1 16 7V10M12 14V17");
        icon("moon","M20.8 14A9.1 9.1 0 0 1 10 3.2A9.1 9.1 0 1 0 20.8 14Z");
        icon("sun|theme","M12 7A5 5 0 1 1 11.99 7Z M12 1.5V3.5 M12 20.5V22.5 M1.5 12H3.5 M20.5 12H22.5 M4.5 4.5L6 6 M18 18L19.5 19.5 M4.5 19.5L6 18M18 6L19.5 4.5");
        icon("monitor",frame+"M7 22H17M12 20V22");
        icon("picture-in-picture|mini-mode",frame+"M11 11H18V17H11Z");
        icon("terminal",frame+"M7 9L10 12L7 15M13 15H17");
        icon("browser",frame+"M3 9H21M6 6.5h.3M9 6.5h.3");
        icon("columns",frame+"M9 4V20M15 4V20");
        icon("sidebar",frame+"M10 4V20M6.5 8V12");
        icon("all|grid","M3 3H10V10H3ZM14 3H21V10H14ZM3 14H10V21H3ZM14 14H21V21H14Z");
        icon("options","M3 6H9M13 6H21M3 12H15M19 12H21M3 18H5M9 18H21 M9 4V8H13V4ZM15 10V14H19V10ZM5 16V20H9V16Z");
        icon("more","M4 12h.8 M11.6 12h.8 M19.2 12h.8");
        icon("calendar",frame+"M3 10H21M8 2V6M16 2V6M8 14H11M14 14H16M8 17H10");
        icon("shield|checksum","M12 2L21 6V11Q20.5 18.5 12 22Q3.5 18.5 3 11V6Z M8 12L11 15L16 9");
        icon("link","M9.5 7L12.6 3.9A5.3 5.3 0 0 1 20.1 11.4L17 14.5M7 9.5L3.9 12.6A5.3 5.3 0 0 0 11.4 20.1L14.5 17M8.5 15.5L15.5 8.5");
        icon("external|export","M13 4H20V11M20 4L10 14M8 5H5Q3 5 3 7V19Q3 21 5 21H17Q19 21 19 19V16");
        icon("import","M4 4L14 14M7 14H14V7 M3 11V19Q3 21 5 21H19Q21 21 21 19V5Q21 3 19 3H11");
        icon("file|Other",sheet);
        icon("Documents|file-document|file-pdf",sheet+"M8 12H16M8 16H13");
        icon("file-code",sheet+"M10 11L7.5 14L10 17M14 11L16.5 14L14 17");
        icon("Video|file-video",frame+"M10 8L16 12L10 16Z");
        icon("Audio|file-audio","M9 17V6L20 3V15 M9 10L20 7 M9 17A3.5 3 0 1 1 2 17A3.5 3 0 1 1 9 17 M20 15A3.5 3 0 1 1 13 15A3.5 3 0 1 1 20 15");
        icon("Images|file-image",frame+"M3 16L9 10L18 20 M13 14L17 10L21 14M14 7.5h.5");
        icon("Apps|file-exe","M12 2L21 7V17L12 22L3 17V7Z M3 7L12 12L21 7M12 12V22M7.5 4.5L16.5 9.5");
        icon("Archives|file-archive",sheet+"M9 3V5H11V7H9V9H11V11 M8 13H12V17H8Z");
        icon("folder","M2 6Q2 4 4 4H9L12 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z");
        icon("folder-open","M2 18V5Q2 3 4 3H9L12 6H18Q20 6 20 8 M2 18L5 10H22L19 20H4Q2 20 2 18Z");
        icon("hard-drive","M2 14L6 4H18L22 14V20H2Z M2 14H22M6 17h.4M10 17h.4");
        icon("filter","M2 4H22L14 13V19L10 21V13Z");
        icon("search|Search","M10 3A7 7 0 1 1 9.99 3Z M15 15L21 21");
        icon("move","M3 7H19M14 2L19 7L14 12M21 17H5M10 12L5 17L10 22");
        icon("star","M12 2L15 9L22 12L15 15L12 22L9 15L2 12L9 9Z");
        icon("pipette","M5 15L16 4Q20 1 21 5L20 8L9 19H5Z M11 5L19 13 M5 19L3 21");
        icon("copy","M9 9H21V21H9Z M5 16H3V3H16V5");
        icon("clipboard",sheet+"M8 3V6H12V3M8 13H15M8 16H14");
        icon("retry|refresh-url","M4 10A8.5 8.5 0 1 1 5 17M3 4V10H9");
        icon("trash","M3 6H21M9 6V3H15V6M5 6L7 21H17L19 6M10 10V16M14 10V16");
        icon("delete-completed","M2 4H22V9H2Z M4 9V20H20V9M9 13H15");
        icon("pin","M10 3L21 14M13 6L7 10L4 10L14 20V17L18 11M9 15L3 21");
        icon("bell","M4 17L6 13V9A6 6 0 0 1 18 9V13L20 17Z M10 20Q12 23 14 20M12 2V3");
        icon("sound","M3 9H7L12 5V19L7 15H3ZM16 9Q19 12 16 15M19 6Q25 12 19 18");
        icon("eye","M2 12Q12 -3 22 12Q12 27 2 12Z M12 9A3 3 0 1 1 11.99 9Z");
        return set;
    }
}
}
