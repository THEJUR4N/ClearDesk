using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Net;
using System.Text;

namespace Azul {
class Theme {
    public bool Dark=true,Motion=true;
    public int Effect,Opacity=65;
    public bool Whole;
    public readonly GradientMesh Gradient=new GradientMesh();
    public readonly GradientMotion GradientAnimation=new GradientMotion();
    public bool ShowsBackground{get{return Whole||Gradient.Active;}}
    public Color TextColor=Color.White;
    internal static Color Opaque(Color c){return Color.FromArgb(255,c.R,c.G,c.B);}
    public Color Accent=Color.FromArgb(36,106,214);
    public Color Canvas{get{return Dark?Color.FromArgb(13,19,30):Color.FromArgb(243,246,251);}}
    public Color Card{get{return Dark?Color.FromArgb(25,35,50):Color.White;}}
    public Color Backdrop{get{return Effects.Mix(Canvas,Accent,Dark?.20:.09);}}
    public Color Surface(Color fill){return Legible(Effects.Mix(Backdrop,fill,Opacity/100.0));}
    public Color PanelSurface{get{return Surface(Canvas);}}
    public Color FieldSurface{get{return Surface(Effects.Mix(Card,Accent,Dark?.17:.10));}}
    public Color RowSurface{get{return Surface(Effects.Mix(Card,Accent,Dark?.26:.17));}}
    public Color HeaderSurface{get{return Surface(Effects.Mix(Card,Accent,Dark?.58:.42));}}
    public Color SelectionSurface{get{return Surface(Accent);}}
    public Color SelectionInk{get{return Ink;}}
    public Color Ink{get{return TextColor;}}
    public Color Muted{get{return Ink;}}
    static double Linear(int n){return n<=10?n/3294.6:Math.Pow((n/255.0+.055)/1.055,2.4);}
    static double Luminance(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    internal static double Contrast(Color a,Color b){double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
    internal Color Legible(Color fill){
        if(Contrast(Ink,fill)>=4.5)return Opaque(fill);
        Color towards=Luminance(Ink)>.179?Color.Black:Color.White;
        double low=0,high=1;
        for(int i=0;i<9;i++){
            double middle=(low+high)/2;
            if(Contrast(Ink,Effects.Mix(fill,towards,middle))>=4.5)high=middle;else low=middle;
        }
        return Effects.Mix(fill,towards,high);
    }
    private readonly string settingsKey;
    public Theme():this(@"Software\ClearDesk\Aspecto"){}
    internal Theme(string keyPath){settingsKey=keyPath;try{using(var key=Registry.CurrentUser.OpenSubKey(settingsKey)){
        if(key!=null){TextColor=Opaque(Color.FromArgb(Convert.ToInt32(key.GetValue("ColorTexto",Color.White.ToArgb()))));Dark=Convert.ToInt32(key.GetValue("Oscuro",1))!=0;Motion=Convert.ToInt32(key.GetValue("Movimiento",1))!=0;int old=Math.Max(0,Math.Min(2,Convert.ToInt32(key.GetValue("Acento",0))));
            Accent=Color.FromArgb(Convert.ToInt32(key.GetValue("RGB",new[]{Accent,Color.FromArgb(0,115,95),Color.FromArgb(109,78,192)}[old].ToArgb())));
            Effect=Math.Max(0,Math.Min(Effects.Names.Length-1,Convert.ToInt32(key.GetValue("Efecto",0))));
            Whole=Convert.ToInt32(key.GetValue("Fondo",0))!=0;Opacity=Math.Max(0,Math.Min(100,Convert.ToInt32(key.GetValue("Opacidad",65))));Gradient.Load(key.GetValue("GradienteLibre",""));GradientAnimation.Load(key.GetValue("MovimientoGradiente",""));}
    }}catch{}}
    public void Save(){using(var key=Registry.CurrentUser.CreateSubKey(settingsKey)){key.SetValue("Oscuro",Dark?1:0);key.SetValue("Movimiento",Motion?1:0);key.SetValue("RGB",Accent.ToArgb());key.SetValue("ColorTexto",TextColor.ToArgb());key.SetValue("Efecto",Effect);key.SetValue("Fondo",Whole?1:0);key.SetValue("Opacidad",Opacity);key.SetValue("GradienteLibre",Gradient.Serialize());key.SetValue("MovimientoGradiente",GradientAnimation.Save());}}
    void ApplyButton(Button button){
        button.UseVisualStyleBackColor=false;button.FlatStyle=FlatStyle.Flat;
        button.FlatAppearance.BorderColor=Accent;
        button.FlatAppearance.MouseOverBackColor=Surface(Effects.Mix(Accent,Canvas,.22));
        button.FlatAppearance.MouseDownBackColor=Surface(Effects.Mix(Accent,Canvas,.34));
        var owner=button.FindForm() as Window;
        button.BackColor=owner!=null&&ShowsBackground?Accent:SelectionSurface;button.ForeColor=SelectionInk;
    }
    void ApplyHeaderButtons(Control root){
        foreach(Control child in root.Controls){var b=child as Button;if(b!=null)ApplyButton(b);else {child.ForeColor=Ink;if(child is Label)child.BackColor=Legible(Color.FromArgb(22,36,56));ApplyHeaderButtons(child);}}
    }
    internal void ApplyCombo(ComboBox combo){
        combo.FlatStyle=FlatStyle.Flat;combo.BackColor=FieldSurface;combo.ForeColor=Ink;
        combo.DrawMode=DrawMode.OwnerDrawFixed;
        combo.DrawItem-=DrawChoice;combo.DrawItem+=DrawChoice;
    }
    void DrawChoice(object sender,DrawItemEventArgs e){
        var combo=sender as ComboBox;var list=sender as ListBox;
        if(e.Index<0)return;
        string text=combo!=null?combo.GetItemText(combo.Items[e.Index]):list.GetItemText(list.Items[e.Index]);
        bool selected=(e.State&DrawItemState.Selected)!=0;
        PaintChoice(e.Graphics,e.Bounds,text,e.Font,selected?SelectionSurface:FieldSurface,selected?SelectionInk:Ink);
        if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    }
    static void PaintChoice(Graphics g,Rectangle rect,string text,Font font,Color background,Color foreground){
        using(var fill=new SolidBrush(background))g.FillRectangle(fill,rect);
        rect.Inflate(-4,0);
        if(rect.Width>0)TextRenderer.DrawText(g,text,font,rect,foreground,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
    void DrawColumn(object sender,DrawListViewColumnHeaderEventArgs e){
        PaintChoice(e.Graphics,e.Bounds,e.Header.Text,e.Font,HeaderSurface,Ink);
    }
    void DrawListRow(object sender,DrawListViewItemEventArgs e){
        if(((ListView)sender).View!=View.Details)e.DrawDefault=true;
    }
    void DrawListCell(object sender,DrawListViewSubItemEventArgs e){
        bool status=!e.Item.UseItemStyleForSubItems&&e.Header.Text=="Resultado";
        var bg=e.Item.Selected?SelectionSurface:status?e.SubItem.BackColor:(e.ItemIndex%2==0?FieldSurface:RowSurface);
        var fg=Ink;
        PaintChoice(e.Graphics,e.Bounds,e.SubItem.Text,e.Item.Font,bg,fg);
    }
    void DrawTab(object sender,DrawItemEventArgs e){
        var tab=(TabControl)sender;
        if(e.Index<0||e.Index>=tab.TabPages.Count)return;
        bool active=e.Index==tab.SelectedIndex;
        PaintChoice(e.Graphics,e.Bounds,tab.TabPages[e.Index].Text,e.Font,active?SelectionSurface:HeaderSurface,active?SelectionInk:Ink);
        if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
    }
    public void Apply(Control root){
        if(root is Wave){ApplyHeaderButtons(root);return;}
        root.ForeColor=Ink;
        root.BackColor=root is AnimationHost?Canvas:(root is Form || root is Panel || root is Label || root is CheckBox || root is TrackBar)?PanelSurface:FieldSurface;
        var button=root as Button;if(button!=null)ApplyButton(button);
        var check=root as ReadableCheckBox;if(check!=null)check.DisabledInk=Ink;
        var form=root as Form;if(form!=null)CaptionInk.Apply(form,Ink,Legible(Accent));
        var combo=root as ComboBox;if(combo!=null)ApplyCombo(combo);
        var location=root as ListBox;if(location!=null){location.DrawMode=DrawMode.OwnerDrawFixed;location.DrawItem-=DrawChoice;location.DrawItem+=DrawChoice;}
        var reports=root as ListView;if(reports!=null){reports.OwnerDraw=true;reports.DrawColumnHeader-=DrawColumn;reports.DrawColumnHeader+=DrawColumn;reports.DrawItem-=DrawListRow;reports.DrawItem+=DrawListRow;reports.DrawSubItem-=DrawListCell;reports.DrawSubItem+=DrawListCell;}
        var tabs=root as TabControl;if(tabs!=null){tabs.DrawMode=TabDrawMode.OwnerDrawFixed;tabs.DrawItem-=DrawTab;tabs.DrawItem+=DrawTab;}
        var grid=root as DataGridView;
        if(grid!=null){grid.BackgroundColor=PanelSurface;grid.GridColor=Surface(Canvas);grid.DefaultCellStyle.BackColor=FieldSurface;grid.DefaultCellStyle.ForeColor=Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor=RowSurface;
            grid.DefaultCellStyle.SelectionBackColor=SelectionSurface;grid.DefaultCellStyle.SelectionForeColor=SelectionInk;
            grid.ColumnHeadersDefaultCellStyle.BackColor=HeaderSurface;grid.ColumnHeadersDefaultCellStyle.ForeColor=Ink;return;}
        foreach(Control child in root.Controls)Apply(child);
    }
}
class Wave:Panel {
    public Theme Skin;double offset;
    public Wave(Theme theme){Skin=theme;DoubleBuffered=true;ResizeRedraw=true;}
    public void Advance(double time){if(Skin.Motion && Skin.Effect!=Effects.None && Visible){offset=time*.1;Invalidate();}}
    protected override void OnPaintBackground(PaintEventArgs args){
        var owner=FindForm() as Window;
        if(owner!=null&&owner.Glass(this,args.Graphics,args.ClipRectangle,false))return;
        if(Width<2||Height<2)base.OnPaintBackground(args);else Effects.Draw(args.Graphics,Width,Height,Skin,offset,true);
    }
}
class Filter {
    public int Origin,Affinity;
    public string Drive="";
    public bool Actionable;
    public bool Accept(Item app){return (Origin==0 || app.Source==new[]{"","Instalado","Paquete Windows","Ejecutable"}[Origin]) &&
        app.Score>=new[]{0,90,100}[Affinity] && (!Actionable || app.CanRemove || app.CanReset || app.Temp!="");}
}
static class Studio {
    static ComboBox Select(string[] choices,int index){
        var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=280};box.Items.AddRange(choices);box.SelectedIndex=index;return box;
    }
    static Form Sheet(Form owner,string title,int width,int height){
        return new Form{Text=title+" · ClearDesk",Icon=owner.Icon,Size=new Size(width,height),MinimumSize=new Size(width-50,height-40),Font=owner.Font,StartPosition=FormStartPosition.CenterParent};
    }
    static FlowLayoutPanel Stack(Form form){
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(18,12,18,12)};
        form.Controls.Add(panel);return panel;
    }
    static Label Line(string text,int width){return new Label{Text=text,AutoSize=true,MaximumSize=new Size(width,0),Margin=new Padding(3,8,3,5)};}
    static void Footer(Form form,string accept){
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};
        var cancel=new MotionButton{Text="Cancelar",DialogResult=DialogResult.Cancel,AutoSize=true};
        bar.Controls.Add(cancel);bar.Controls.Add(new MotionButton{Text=accept,DialogResult=DialogResult.OK,AutoSize=true});
        form.Controls.Add(bar);form.CancelButton=cancel;form.AcceptButton=cancel;
    }
    internal static void Notice(Form owner,Theme theme,string message,string title="ClearDesk"){
        using(var dialog=Sheet(owner,title,590,290)){
            var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=message};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};
            var close=new MotionButton{Text="Aceptar",AutoSize=true,DialogResult=DialogResult.OK};
            bar.Controls.Add(close);dialog.Controls.Add(body);dialog.Controls.Add(bar);
            dialog.AcceptButton=close;dialog.CancelButton=close;theme.Apply(dialog);dialog.ShowDialog(owner);
        }
    }
    public static bool Settings(Form owner,Theme theme,Filter filter,bool appearance){
        if(appearance)return Appearance((Window)owner,theme);
        using(var dialog=Sheet(owner,appearance?"Apariencia":"Filtros de búsqueda",470,420)){
            var panel=Stack(dialog);
            var origin=Select(new[]{"Todos los orígenes","Instalados clásicos","Paquetes de Windows","Ejecutables en disco"},filter.Origin);
            var affinity=Select(new[]{"Incluir nombres parecidos","Nombre exacto o contenido","Solo nombre exacto"},filter.Affinity);
            var drives=new[]{"Todas las unidades locales y extraíbles"}.Concat(DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable).Select(d=>d.Name)).ToArray();
            var drive=Select(drives,Math.Max(0,Array.IndexOf(drives,filter.Drive)));
            var actions=new ReadableCheckBox{Text="Solo programas con acciones disponibles",AutoSize=true,Checked=filter.Actionable};
            {panel.Controls.Add(Line("Origen",360));panel.Controls.Add(origin);panel.Controls.Add(Line("Coincidencia",360));panel.Controls.Add(affinity);panel.Controls.Add(Line("Unidad para la exploración de ejecutables",360));panel.Controls.Add(drive);panel.Controls.Add(actions);}
            Footer(dialog,"Aplicar");theme.Apply(dialog);if(dialog.ShowDialog(owner)!=DialogResult.OK)return false;
            {filter.Origin=origin.SelectedIndex;filter.Affinity=affinity.SelectedIndex;filter.Drive=drive.SelectedIndex==0?"":drives[drive.SelectedIndex];filter.Actionable=actions.Checked;}
            return true;
        }
    }
    public static void Locations(Form owner,Theme theme,string title,string[] paths){
        using(var form=Sheet(owner,"Ubicaciones de "+title,830,365)){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            var hint=new Label{Text="Selecciona una ruta y ábrela en el Explorador. Puedes volver y abrir las demás.",Dock=DockStyle.Fill};
            var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,AccessibleName="Ubicaciones verificadas"};
            list.Items.AddRange(paths);list.SelectedIndex=0;
            var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            var close=new MotionButton{Text="Cerrar",AutoSize=true,DialogResult=DialogResult.Cancel};
            var open=new MotionButton{Text="Abrir ruta elegida",AutoSize=true};
            EventHandler launch=delegate{if(list.SelectedItem is string)Window.OpenLocation(form,(string)list.SelectedItem);};
            open.Click+=launch;list.DoubleClick+=launch;form.CancelButton=close;form.AcceptButton=open;
            bar.Controls.Add(close);bar.Controls.Add(open);layout.Controls.Add(hint);layout.Controls.Add(list);layout.Controls.Add(bar);
            form.Controls.Add(layout);theme.Apply(form);form.ShowDialog(owner);
        }
    }
    static bool Appearance(Window owner,Theme theme){
        bool dark=theme.Dark,whole=theme.Whole,motion=theme.Motion;
        int effect=theme.Effect,opacity=theme.Opacity;Color accent=theme.Accent,initialTextColor=theme.TextColor;
        string initialMotion=theme.GradientAnimation.Save();
        using(var initialGradient=theme.Gradient.Copy())
        using(var dialog=Sheet(owner,"Apariencia",510,638)){
            var panel=Stack(dialog);var mode=Select(new[]{"Oscuro","Claro"},dark?0:1);
            var galleryOrder=new[]{Effects.None}.Concat(Enumerable.Range(0,Effects.Names.Length).Where(i=>i!=Effects.None)).ToArray();
            var gallery=Select(galleryOrder.Select(i=>Effects.Names[i]).ToArray(),Array.IndexOf(galleryOrder,effect));
            var all=new ReadableCheckBox{Text="Fondo en toda la ventana principal",Checked=whole,AutoSize=true};
            var moving=new ReadableCheckBox{Text="Animar el fondo",Checked=motion,AutoSize=true};
            var slider=new TrackBar{Width=350,Minimum=0,Maximum=100,TickFrequency=5,Value=100-opacity};
            var label=Line("",360);var color=new MotionButton{AutoSize=true};
            var hex=new TextBox{Width=150,MaxLength=7,Text="#"+(theme.Accent.ToArgb()&0xffffff).ToString("X6")};
            var textPicker=new MotionButton{AutoSize=true};
            var whiteText=new MotionButton{Text="Restablecer a blanco",AutoSize=true};
            var textOptions=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
            textOptions.Controls.Add(textPicker);textOptions.Controls.Add(whiteText);
            var gradientButtons=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
            var editGradient=new MotionButton{Text="Configurar gradiente",AutoSize=true};
            var resetGradient=new MotionButton{Text="Restablecer gradiente",AutoSize=true};
            var animateGradient=new MotionButton{Text="Animación del gradiente",AutoSize=true};
            gradientButtons.Controls.Add(editGradient);gradientButtons.Controls.Add(resetGradient);
            panel.Controls.Add(Line("Tema",360));panel.Controls.Add(mode);panel.Controls.Add(Line("Color del texto",360));panel.Controls.Add(textOptions);panel.Controls.Add(Line("Animación",360));panel.Controls.Add(gallery);
            panel.Controls.Add(moving);panel.Controls.Add(all);panel.Controls.Add(gradientButtons);panel.Controls.Add(animateGradient);panel.Controls.Add(label);panel.Controls.Add(slider);panel.Controls.Add(color);panel.Controls.Add(Line("Color hexadecimal (#RRGGBB)",360));panel.Controls.Add(hex);
            Footer(dialog,"Guardar");Action refresh=delegate{theme.Dark=mode.SelectedIndex==0;theme.Effect=galleryOrder[gallery.SelectedIndex];theme.Whole=all.Checked;theme.Motion=moving.Checked;theme.Opacity=100-slider.Value;
                label.Text="Transparencia de fondos (sin cambiar el texto)   "+slider.Value+" %";
                theme.Apply(dialog);textPicker.Text="Elegir color del texto   #"+(theme.Ink.ToArgb()&0xffffff).ToString("X6");whiteText.Enabled=theme.Ink.ToArgb()!=Color.White.ToArgb();resetGradient.Enabled=theme.Gradient.Points.Count>0;color.Text="Elegir color   "+ColorTranslator.ToHtml(theme.Accent);color.BackColor=theme.Surface(theme.Accent);color.ForeColor=theme.Ink;owner.StyleWindow();};
            editGradient.Click+=delegate{if(GradientEditor.Edit(dialog,theme,owner.ClientSize))refresh();};
            resetGradient.Click+=delegate{theme.Gradient.Load("");refresh();};
            animateGradient.Click+=delegate{if(GradientMotionEditor.Edit(dialog,theme))refresh();};
            mode.SelectedIndexChanged+=delegate{refresh();};gallery.SelectedIndexChanged+=delegate{refresh();};all.CheckedChanged+=delegate{refresh();};moving.CheckedChanged+=delegate{refresh();};
            slider.ValueChanged+=delegate{refresh();};
            hex.TextChanged+=delegate{string value=hex.Text.TrimStart('#');int rgb;if(value.Length==6 && Int32.TryParse(value,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out rgb)){theme.Accent=Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);refresh();}};
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs args){if(dialog.DialogResult==DialogResult.OK && !System.Text.RegularExpressions.Regex.IsMatch(hex.Text,@"^#?[0-9a-fA-F]{6}$")){args.Cancel=true;Notice(dialog,theme,"Escribe seis dígitos hexadecimales, por ejemplo #2C8EFF.");hex.Focus();}};
            color.Click+=delegate{using(var picker=new ColorDialog{Color=theme.Accent,FullOpen=true,AnyColor=true})if(picker.ShowDialog(dialog)==DialogResult.OK){hex.Text="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");}};
            textPicker.Click+=delegate{using(var picker=new ColorDialog{Color=theme.TextColor,FullOpen=true,AnyColor=true})
                if(picker.ShowDialog(dialog)==DialogResult.OK){theme.TextColor=Theme.Opaque(picker.Color);refresh();}};
            whiteText.Click+=delegate{theme.TextColor=Color.White;refresh();};
            refresh();
            if(dialog.ShowDialog(owner)!=DialogResult.OK){theme.Dark=dark;theme.Whole=whole;theme.Motion=motion;theme.Effect=effect;theme.Opacity=opacity;theme.Accent=accent;theme.TextColor=initialTextColor;theme.Gradient.Replace(initialGradient);theme.GradientAnimation.Load(initialMotion);owner.StyleWindow();return false;}
            refresh();try{theme.Save();}catch{Notice(owner,theme,"El aspecto se aplicó solo a esta sesión.");}return true;
        }
    }
    public static bool Protect(Form owner,Theme theme,Job job){
        var options=job.Options.ToArray();if(options.Length==0)return true;
        using(var dialog=Sheet(owner,"Datos de "+job.App.Name,620,435)){
            var panel=Stack(dialog);var heading=Line(job.App.Name,520);heading.Font=new Font(owner.Font.FontFamily,16,FontStyle.Bold);panel.Controls.Add(heading);
            panel.Controls.Add(Line("¿Qué datos quieres conservar al "+Engine.Actions[job.Requested].ToLowerInvariant()+"?",510));
            var checks=new List<CheckBox>();
            foreach(string label in options){var choice=new ReadableCheckBox{Text=label,AutoSize=true,Checked=true};checks.Add(choice);panel.Controls.Add(choice);}
            var hint=Line("",510);panel.Controls.Add(hint);
            Action refresh=delegate{job.Keep.Clear();job.Keep.AddRange(checks.Where(box=>box.Checked).Select(box=>box.Text));
                hint.Text=job.Limit && job.Requested!=0?"Con esta protección se ejecutará solo la limpieza mínima. El programa seguirá instalado.":
                    job.Requested==0?"La limpieza mínima se limita a caché reconocida o temporales del paquete.":
                    job.Keep.Count==0?"Has autorizado la acción completa dentro del alcance que revisarás a continuación.":"Se excluirán las categorías marcadas del recorrido de archivos.";
                if(job.App.Spotify && job.Keep.Contains(Job.Offline))hint.Text+=" Las descargas dependen de la cuenta. También se conserva su perfil.";
            };
            foreach(var box in checks)box.CheckedChanged+=delegate{refresh();};refresh();Footer(dialog,"Revisar plan");theme.Apply(dialog);
            return dialog.ShowDialog(owner)==DialogResult.OK;
        }
    }
    public static Dictionary<string,long[]> Space(){
        var result=new Dictionary<string,long[]>();
        foreach(var drive in DriveInfo.GetDrives())try{if(drive.DriveType==DriveType.Fixed && drive.IsReady)result[drive.Name]=new[]{drive.AvailableFreeSpace,drive.TotalSize};}catch(IOException){}catch(UnauthorizedAccessException){}
        return result;
    }
    internal static void History(Form owner,Theme theme,ActivityLog log){
        using(var form=Sheet(owner,"Historial",920,580)){
            var rows=log.Snapshot();
            var top=new Label{Dock=DockStyle.Top,Height=59,Padding=new Padding(8),Text=log.Warning!=""?log.Warning:
                rows.Length==0?"Aún no hay acciones guardadas. Las simulaciones no se guardan.":"Acciones guardadas en este equipo · hasta "+ActivityLog.Limit+" registros · no incluye simulaciones."};
            var detail=new TextBox{Dock=DockStyle.Bottom,Height=68,ReadOnly=true,Multiline=true};
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false};
            list.Columns.Add("Fecha y hora",160);list.Columns.Add("Programa",238);list.Columns.Add("Acción",153);list.Columns.Add("Resultado",124);list.Columns.Add("Eliminado",105);
            foreach(var row in rows){
                var line=new ListViewItem(new[]{row.At.ToLocalTime().ToString("g"),row.Name,Engine.Actions[row.Effective],row.State,
                    row.Counted?Engine.Format(row.Bytes):"Sin medición"});
                line.Tag=row;list.Items.Add(line);
            }
            Action details=delegate{
                var row=list.SelectedItems.Count>0?(HistoryEntry)list.SelectedItems[0].Tag:null;
                detail.Text=row==null?"":("Solicitado: "+Engine.Actions[row.Requested]+" · Ejecutado: "+Engine.Actions[row.Effective]+"\r\n"+
                    (row.Counted?row.Files+" archivos eliminados · "+row.Skipped+" incidencias · "+row.Protected+" exclusiones.":"No se informó el tamaño de los archivos eliminados."));
            };
            list.SelectedIndexChanged+=delegate{details();};
            if(list.Items.Count>0){list.Items[0].Selected=true;details();}
            var foot=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=41,FlowDirection=FlowDirection.RightToLeft};
            var close=new MotionButton{Text="Cerrar",AutoSize=true,DialogResult=DialogResult.OK};
            var open=new MotionButton{Text="Ver informe",AutoSize=true,Enabled=list.SelectedItems.Count>0};
            Action view=delegate{
                if(list.SelectedItems.Count==0)return;
                var selected=(HistoryEntry)list.SelectedItems[0].Tag;
                var results=log.ForReport(selected).Select(entry=>new Outcome{
                    Job=new Job{App=new Item{Name=entry.Name},Requested=entry.Requested,SavedEffective=entry.Effective},
                    State=entry.State,Note="Resultado guardado: "+entry.State+". "+(String.IsNullOrEmpty(entry.Diagnostic)?"Las rutas de archivos y los errores detallados no se guardan en el historial.":entry.Diagnostic),
                    Files=entry.Files,Bytes=entry.Bytes,Skipped=entry.Skipped,Protected=entry.Protected,Counted=entry.Counted,Historical=true
                }).ToList();
                Results(form,theme,results,selected.Before,selected.After);
            };
            list.SelectedIndexChanged+=delegate{open.Enabled=list.SelectedItems.Count>0;};list.DoubleClick+=delegate{view();};open.Click+=delegate{view();};
            foot.Controls.Add(close);foot.Controls.Add(open);form.CancelButton=close;
            form.Controls.Add(list);form.Controls.Add(detail);form.Controls.Add(foot);form.Controls.Add(top);
            theme.Apply(form);
            foreach(ListViewItem line in list.Items){line.UseItemStyleForSubItems=false;line.SubItems[3].BackColor=theme.Surface(StatusColor(((HistoryEntry)line.Tag).State));line.SubItems[3].ForeColor=theme.Ink;}
            form.ShowDialog(owner);
        }
    }
    public static void Results(Form owner,Theme theme,List<Outcome> results,Dictionary<string,long[]> before,Dictionary<string,long[]> after){
        bool simulated=results.Any(row=>row.Simulation);
        using(var form=Sheet(owner,simulated?"Informe de simulación":"Informe de actividad",920,665)){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(14)};
            foreach(int height in new[]{72,120,0,46})layout.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));
            form.Controls.Add(layout);
            var title=new Wave(theme){Dock=DockStyle.Fill};
            title.Controls.Add(new Label{Text=simulated?"Simulación · sin cambios":"Informe de actividad",ForeColor=Color.White,BackColor=Color.Transparent,Font=new Font(owner.Font.FontFamily,18,FontStyle.Bold),AutoSize=true,Location=new Point(14,5)});
            title.Controls.Add(new Label{Text=DateTime.Now.ToString("f"),ForeColor=Color.White,BackColor=Color.Transparent,AutoSize=true,Location=new Point(16,43)});layout.Controls.Add(title,0,0);
            var stats=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Padding=new Padding(0,8,0,8)};
            long bytes=results.Sum(row=>row.Bytes);int done=results.Count(row=>row.State=="Completada"||row.State=="Desinstalada");
            string[] values={results.Any(row=>row.Counted)?Engine.Format(bytes):"Sin medición",done+" / "+results.Count,results.Count(row=>row.State=="Desinstalada").ToString()};
            string[] labels={"Archivos eliminados · tamaño lógico","Acciones completadas","Desinstalaciones verificadas"};
            if(simulated){labels[0]="Tamaño lógico candidato";labels[1]="Operaciones revisadas";values[1]=results.Count(row=>row.State=="Simulada"||row.State=="Solo plan"||row.State=="Sin cambios")+" / "+results.Count;}
            var cards=new List<Panel>();var amounts=new List<Label>();
            for(int index=0;index<3;index++){
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.33f));var card=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8)};cards.Add(card);
                var amount=new Label{Text=values[index],Dock=DockStyle.Fill,Font=new Font(owner.Font.FontFamily,20,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};amounts.Add(amount);card.Controls.Add(amount);
                card.Controls.Add(new Label{Text=labels[index],Dock=DockStyle.Bottom,Height=30});stats.Controls.Add(card,index,0);
            }
            layout.Controls.Add(stats,0,1);var tabs=new TabControl{Dock=DockStyle.Fill};var activity=new TabPage("Operaciones");var storage=new TabPage("Almacenamiento");tabs.TabPages.Add(activity);tabs.TabPages.Add(storage);layout.Controls.Add(tabs,0,2);
            var detail=new TextBox{Dock=DockStyle.Bottom,Height=100,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical};
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false};activity.Controls.Add(list);activity.Controls.Add(detail);
            foreach(var col in new[]{"Programa","Acción efectiva","Resultado",simulated?"Tamaño candidato":"Tamaño eliminado"})list.Columns.Add(col,195);
            foreach(var row in results){var line=new ListViewItem(new[]{row.Job.App.Name,Engine.Actions[row.Job.Effective],row.State,row.Counted?Engine.Format(row.Bytes):"Sin medición"});line.Tag=row;list.Items.Add(line);}
            var distribution=new Panel{Dock=DockStyle.Top,Height=62};
            var groups=results.GroupBy(row=>row.State).OrderByDescending(group=>group.Count()).ToArray();
            distribution.Paint+=delegate(object sender,PaintEventArgs args){
                var graph=args.Graphics;int left=8,total=Math.Max(1,distribution.Width-16),processed=0;
                foreach(var group in groups){
                    processed+=group.Count();int right=8+(int)Math.Round(total*processed/(double)results.Count);
                    using(var brush=new SolidBrush(theme.Surface(StatusColor(group.Key))))graph.FillRectangle(brush,left,10,Math.Max(1,right-left-1),10);left=right;
                }
                TextRenderer.DrawText(graph,String.Join("   ·   ",groups.Select(group=>group.Key+"  "+group.Count())),owner.Font,new Rectangle(7,24,total,37),theme.Ink,TextFormatFlags.Left|TextFormatFlags.WordBreak);
            };
            activity.Controls.Add(distribution);
            list.SelectedIndexChanged+=delegate{if(list.SelectedItems.Count>0)detail.Text=((Outcome)list.SelectedItems[0].Tag).Detail();};
            if(list.Items.Count>0){list.Items[0].Selected=true;detail.Text=results[0].Detail();}
            var charts=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};storage.Controls.Add(charts);
            charts.Controls.Add(Line(simulated?"Tamaño lógico candidato por programa":"Tamaño lógico eliminado por programa",700));
            long max=results.Max(row=>row.Bytes);
            foreach(var row in results.Where(row=>row.Counted))Bar(charts,row.Job.App.Name+"   ·   "+Engine.Format(row.Bytes),max==0?0:row.Bytes/(double)max,theme.Surface(theme.Accent));
            if(!results.Any(row=>row.Counted))charts.Controls.Add(Line("Windows o el desinstalador gestionó los archivos sin comunicar sus tamaños.",720));
            var diskLines=new List<string>();if(!simulated)charts.Controls.Add(Line("Espacio libre del volumen · incluye actividad de otros procesos",720));
            if(!simulated && !before.Keys.Any(after.ContainsKey))charts.Controls.Add(Line("No hay una medición de antes y después guardada para esta operación.",720));
            foreach(string drive in before.Keys.Where(key=>!simulated && after.ContainsKey(key))){
                long start=before[drive][0],end=after[drive][0],capacity=after[drive][1];
                string change=(end>=start?"+":"−")+Engine.Format(Math.Abs(end-start));
                diskLines.Add(drive+"  "+Engine.Format(start)+" → "+Engine.Format(end)+"  ("+change+")");
                Bar(charts,drive+"  Antes   "+Engine.Format(start),capacity>0?start/(double)capacity:0,theme.Surface(Color.SlateGray));
                Bar(charts,drive+"  Después   "+Engine.Format(end)+"   ·   "+change,capacity>0?end/(double)capacity:0,theme.Surface(theme.Accent));
            }
            var foot=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            var close=new MotionButton{Text="Cerrar",AutoSize=true,DialogResult=DialogResult.OK};var export=new MotionButton{Text="Exportar informe…",AutoSize=true};foot.Controls.Add(close);foot.Controls.Add(export);layout.Controls.Add(foot,0,3);form.CancelButton=close;
            export.Click+=delegate{using(var save=new SaveFileDialog{FileName="ClearDesk - "+DateTime.Now.ToString("yyyy-MM-dd HH-mm")+".html",Filter="Informe HTML|*.html"})if(save.ShowDialog(form)==DialogResult.OK)try{
                var html=new StringBuilder("<!doctype html><meta charset=utf-8><title>ClearDesk · Informe</title><style>body{background:"+HtmlColor(theme.Legible(Color.FromArgb(16,24,39)))+";color:"+HtmlColor(theme.Ink)+";font:16px system-ui;max-width:850px;margin:3em auto;padding:1em}section{background:"+HtmlColor(theme.Legible(Color.FromArgb(27,41,64)))+";padding:1em 2em;margin:1em 0;border-radius:12px}pre{white-space:pre-wrap}meter{width:100%}</style><h1>ClearDesk · Informe de actividad</h1>");
                if(simulated)html.Append("<h2>Simulación · sin cambios</h2>");
                html.Append(WebUtility.HtmlEncode(DateTime.Now.ToString("f")));foreach(var row in results){
                    html.Append("<section><h2>"+WebUtility.HtmlEncode(row.Job.App.Name)+"</h2><b>"+Engine.Actions[row.Job.Effective]+" · "+row.State+"</b><pre>"+WebUtility.HtmlEncode(row.Detail())+"</pre>");
                    if(row.Counted)html.Append("<meter min=0 max="+Math.Max(1,max)+" value="+row.Bytes+"></meter> "+Engine.Format(row.Bytes));html.Append("</section>");}
                if(!simulated)html.Append("<h2>Espacio libre observado</h2><pre>"+WebUtility.HtmlEncode(String.Join("\r\n",diskLines))+"</pre>");File.WriteAllText(save.FileName,html.ToString(),Encoding.UTF8);
            }catch(Exception ex){Notice(form,theme,ex.Message);}};
            theme.Apply(form);foreach(ListViewItem line in list.Items){var row=(Outcome)line.Tag;line.UseItemStyleForSubItems=false;line.SubItems[2].BackColor=theme.Surface(StatusColor(row.State));line.SubItems[2].ForeColor=theme.Ink;}
            foreach(var card in cards){card.BackColor=theme.FieldSurface;foreach(Control child in card.Controls)child.BackColor=theme.FieldSurface;}
            using(var refresh=new System.Windows.Forms.Timer{Interval=400}){
                string lastDetail=detail.Text;
                refresh.Tick+=delegate{
                    bool changed=false;
                    foreach(ListViewItem line in list.Items){
                        var result=(Outcome)line.Tag;
                        if(line.SubItems[2].Text==result.State)continue;
                        line.SubItems[2].Text=result.State;
                        line.SubItems[2].BackColor=theme.Surface(StatusColor(result.State));line.SubItems[2].ForeColor=theme.Ink;
                        changed=true;
                    }
                    if(changed){
                        amounts[1].Text=results.Count(row=>row.State=="Completada"||row.State=="Desinstalada")+" / "+results.Count;
                        amounts[2].Text=results.Count(row=>row.State=="Desinstalada").ToString();
                        groups=results.GroupBy(row=>row.State).OrderByDescending(group=>group.Count()).ToArray();
                        distribution.Invalidate();
                    }
                    if(list.SelectedItems.Count>0){
                        string latest=((Outcome)list.SelectedItems[0].Tag).Detail();
                        if(lastDetail!=latest){detail.Text=latest;lastDetail=latest;}
                    }
                };
                if(!simulated && results.Any(row=>row.State=="Por verificar"))refresh.Start();
                form.ShowDialog(owner);
            }
        }
    }
    static string HtmlColor(Color color){return "#"+(color.ToArgb()&0xffffff).ToString("X6");}
    static void Bar(FlowLayoutPanel parent,string caption,double ratio,Color tint){
        parent.Controls.Add(Line(caption,710));var bar=new Panel{Width=560,Height=9,Margin=new Padding(3,0,3,6)};
        bar.Paint+=delegate(object sender,PaintEventArgs args){using(var track=new SolidBrush(Color.FromArgb(65,78,96)))args.Graphics.FillRectangle(track,bar.ClientRectangle);
            using(var fill=new SolidBrush(tint))args.Graphics.FillRectangle(fill,0,0,(int)Math.Round(bar.Width*Math.Max(0,Math.Min(1,ratio))),bar.Height);};
        parent.Controls.Add(bar);
    }
    static Color StatusColor(string state){
        switch(state){
            case "Completada":case "Desinstalada":return Color.FromArgb(12,119,94);
            case "Fallida":return Color.FromArgb(166,52,65);
            case "Parcial":case "Alternativa":case "Reinicio":case "Por verificar":return Color.FromArgb(145,91,16);
            case "Simulada":case "Solo plan":return Color.FromArgb(39,99,177);
            default:return Color.FromArgb(81,96,116);
        }
    }
}
}
