using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Azul {
class Window : Form {
    readonly Theme theme=new Theme();
    readonly Filter filters=new Filter();
    readonly Button advanced=new MotionButton(),history=new MotionButton(),historyList=new MotionButton(),appearance=new MotionButton();
    readonly ActivityLog log;
    List<Outcome> lastResults;
    readonly Label signature=new Label();

    Dictionary<string,long[]> lastBefore,lastAfter;
    readonly DataGridView grid=new SurfaceGrid();
    Bitmap frame,raster;double time;
    readonly System.Diagnostics.Stopwatch animationClock=System.Diagnostics.Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer animationTimer=new System.Windows.Forms.Timer{Interval=25};
    double previousFrameSeconds=-1;
    internal long FrameNumber {get;private set;}
    internal Color GridEmptyFill {get{return theme.Card;}}
    public int Alpha{get{return theme.Opacity*255/100;}}
    public Color ButtonInk(Color fill){return theme.Ink;}
    internal Color ButtonTextBacking(Color fill){return theme.Legible(Effects.Mix(Effects.Mix(theme.Canvas,theme.Accent,.12),fill,Alpha/255.0));}
    public bool Glass(Control control,Graphics graphics,Rectangle clip,bool surface){
        if(!theme.ShowsBackground||frame==null||clip.Width<=0||clip.Height<=0||Controls.Count==0)return false;
        var host=Controls[0];
        Point origin=control==host?clip.Location:host.PointToClient(control.PointToScreen(clip.Location));
        FrameBlit.Paint(graphics,frame,clip,origin,theme.Canvas);
        if(surface)Tint(graphics,clip,theme.Card);
        return true;
    }
    internal bool PanelGlass(Control control,Graphics graphics,Rectangle rect){
        if(!Glass(control,graphics,rect,false))return false;
        Tint(graphics,rect,theme.Canvas);return true;
    }
    internal void PaintProgress(Control control,Graphics graphics){
        var rect=control.ClientRectangle;
        if(!PanelGlass(control,graphics,rect))using(var track=new SolidBrush(theme.FieldSurface))graphics.FillRectangle(track,rect);
        int span=Math.Max(18,rect.Width/4);
        int start=(int)(Environment.TickCount&Int32.MaxValue)/9 % Math.Max(1,rect.Width+span)-span;
        using(var bar=new SolidBrush(Color.FromArgb(Alpha,theme.Accent)))graphics.FillRectangle(bar,start,2,span,Math.Max(1,rect.Height-4));
    }
    internal void Tint(Graphics graphics,Rectangle rect,Color fill){if(Alpha==0)return;using(var brush=new SolidBrush(Color.FromArgb(Alpha,fill)))graphics.FillRectangle(brush,rect);}
    bool RunningAnimation{get{return Visible && WindowState!=FormWindowState.Minimized &&
        (Form.ActiveForm==this||OwnedForms.Any(form=>form.Visible&&form.Text.StartsWith("Apariencia"))) && theme.Motion &&
        (theme.Effect!=Effects.None||theme.Gradient.Active&&theme.GradientAnimation.Active);}}
    void UpdateAnimation(){
        bool run=RunningAnimation;
        if(run&&!animationTimer.Enabled){previousFrameSeconds=-1;animationTimer.Start();}
        else if(!run&&animationTimer.Enabled){animationTimer.Stop();previousFrameSeconds=-1;}
    }
    void AnimationTick(Wave header){
        if(!RunningAnimation){UpdateAnimation();return;}
        var watch=System.Diagnostics.Stopwatch.StartNew();
        double now=animationClock.Elapsed.TotalSeconds;
        if(previousFrameSeconds>=0)time+=Math.Min(.14,Math.Max(0,now-previousFrameSeconds))*10;
        previousFrameSeconds=now;
        if(theme.ShowsBackground)Frame();else header.Advance(time);
        animationTimer.Interval=watch.ElapsedMilliseconds<=17?25:watch.ElapsedMilliseconds<=28?33:50;
    }
    void Frame(){
        if(Controls.Count==0)return;
        var host=Controls[0];
        if(!theme.ShowsBackground){
            if(frame!=null){frame.Dispose();frame=null;host.Invalidate(true);grid.Invalidate();}
            if(raster!=null){raster.Dispose();raster=null;}
            return;
        }
        Size size=host.ClientSize;if(size.Width<2||size.Height<2)return;
        var next=frame;
        if(next==null||next.Size!=size)next=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        bool heavy=theme.Effect==20||theme.Gradient.Active&&theme.GradientAnimation.Active;
        double scale=heavy?Math.Min(1,Math.Min(540.0/size.Width,330.0/size.Height)):1;
        Size art=new Size(Math.Max(2,(int)(size.Width*scale)),Math.Max(2,(int)(size.Height*scale)));
        if(art==size){
            if(raster!=null){raster.Dispose();raster=null;}
            using(var graph=Graphics.FromImage(next))Effects.Draw(graph,size.Width,size.Height,theme,time,false,theme.Whole);
        }else{
            if(raster==null||raster.Size!=art){if(raster!=null)raster.Dispose();raster=new Bitmap(art.Width,art.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);}
            using(var graph=Graphics.FromImage(raster))Effects.Draw(graph,art.Width,art.Height,theme,time,false,theme.Whole);
            using(var graph=Graphics.FromImage(next)){
                graph.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                graph.DrawImage(raster,new Rectangle(Point.Empty,size));
            }
        }
        if(next!=frame){var previous=frame;frame=next;if(previous!=null)previous.Dispose();}
        FrameNumber++;
        // The grid and other children consume the just-published bitmap, never an independent animation.
        host.Invalidate(true);
        grid.Invalidate();
    }
    void ClearPanels(Control parent){
        foreach(Control child in parent.Controls){
            if(child is Wave||child is DataGridView)continue;
            if(child is Label||child is CheckBox)child.BackColor=theme.PanelSurface;
            if(child.HasChildren)ClearPanels(child);
        }
    }
    readonly TextBox query=new TextBox();
    readonly Button search=new MotionButton(),execute=new MotionButton(),cancel=new MotionButton();
    readonly ReadableCheckBox disks=new ReadableCheckBox();
    readonly Label status=new Label();
    readonly GlassProgress progress=new GlassProgress();
    readonly ConcurrentQueue<Item> incoming=new ConcurrentQueue<Item>();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    CancellationTokenSource operation;
    volatile string phase="";
    static readonly Color Navy=Color.FromArgb(22,44,73),Blue=Color.FromArgb(25,91,182);
    readonly Bitmap fallback;
    bool cleaning;
    bool rebuildingGrid;
    bool simulatePlan;
    readonly Dictionary<Outcome,DateTime> pendingRemovals=new Dictionary<Outcome,DateTime>();
    DateTime nextRemovalCheck;
    public Window():this(new ActivityLog()){}
    internal Window(ActivityLog log){
        this.log=log;
        Text="ClearDesk";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        fallback=new Bitmap(Icon.ToBitmap(),24,24);
        Font=new Font("Segoe UI",10);BackColor=Color.White;MinimumSize=new Size(910,570);
        Size=new Size(1110,710);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        var layout=new AnimationHost{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(18)};
        foreach(int height in new[]{72,104,0,44,52,24})layout.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));
        Controls.Add(layout);
        var header=new Wave(theme){Dock=DockStyle.Fill};
        header.Controls.Add(new PictureBox{BackColor=Color.Transparent,Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(14,8,54,54)});
        header.Controls.Add(new Label{Text="ClearDesk",BackColor=Color.Transparent,Font=new Font("Segoe UI",19,FontStyle.Bold),ForeColor=Color.White,AutoSize=true,Location=new Point(80,3)});
        header.Controls.Add(new Label{Text="Aplicaciones y almacenamiento",BackColor=Color.Transparent,ForeColor=Color.White,AutoSize=true,Location=new Point(83,44)});
        var tools=new GlassFlow{Dock=DockStyle.Right,Width=438,BackColor=Color.Transparent,Padding=new Padding(0,14,0,0)};
        var style=appearance;style.Text="Apariencia";
        advanced.Text="Filtros";historyList.Text="Historial";history.Text="Informe";history.Enabled=false;
        foreach(var button in new[]{advanced,historyList,style,history}){button.Width=100;button.Height=32;button.FlatStyle=FlatStyle.Flat;button.BackColor=Navy;button.ForeColor=Color.White;tools.Controls.Add(button);}
        header.Controls.Add(tools);
        style.Click+=delegate{if(Studio.Settings(this,theme,filters,true))StyleWindow();};
        advanced.Click+=async delegate{if(Studio.Settings(this,theme,filters,false)){if(filters.Origin==3 || filters.Drive!="")disks.Checked=true;
            advanced.Text=filters.Origin!=0||filters.Affinity!=0||filters.Actionable||filters.Drive!=""?"Filtros •":"Filtros";if(query.Text.Trim().Length>=2)await SearchAsync();}};
        historyList.Click+=delegate{Studio.History(this,theme,log);};
        history.Click+=delegate{if(lastResults!=null)Studio.Results(this,theme,lastResults,lastBefore,lastAfter);};
        layout.Controls.Add(header,0,0);
        var inputs=new GlassTable{Dock=DockStyle.Fill,ColumnCount=3,RowCount=3,Padding=new Padding(0,8,0,0)};
        inputs.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
        inputs.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        inputs.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,86));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));
        inputs.Controls.Add(new Label{Text="Programa",Anchor=AnchorStyles.Left,AutoSize=true},0,0);
        query.Dock=DockStyle.Fill;inputs.Controls.Add(query,1,0);search.Text="Buscar";search.Dock=DockStyle.Fill;inputs.Controls.Add(search,2,0);
        disks.Text="Buscar también en el resto de las unidades locales y extraíbles (puede tardar)";disks.AutoSize=true;
        inputs.Controls.Add(disks,1,1);inputs.SetColumnSpan(disks,2);
        var order=new Label{Text=Discovery.Order,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
        inputs.Controls.Add(order,0,2);inputs.SetColumnSpan(order,3);layout.Controls.Add(inputs,0,1);
        grid.Dock=DockStyle.Fill;grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.AllowUserToResizeRows=false;
        grid.RowHeadersVisible=false;grid.BackgroundColor=Color.FromArgb(245,248,252);grid.BorderStyle=BorderStyle.FixedSingle;
        grid.SelectionMode=DataGridViewSelectionMode.CellSelect;grid.RowTemplate.Height=35;grid.EnableHeadersVisualStyles=false;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Navy;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;grid.ColumnHeadersHeight=36;
        grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(242,247,253);
        grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(206,229,251);grid.DefaultCellStyle.SelectionForeColor=Navy;
        grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="pick",HeaderText="Usar",Width=45});
        grid.Columns.Add(new DataGridViewImageColumn{Name="art",HeaderText="",Width=32,ImageLayout=DataGridViewImageCellLayout.Zoom});
        grid.Columns.Add(new DataGridViewTextBoxColumn{Name="name",HeaderText="Programa",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=120,ReadOnly=true});
        foreach(var pair in new[]{new KeyValuePair<string,int>("Afinidad",83),new KeyValuePair<string,int>("Origen",128),new KeyValuePair<string,int>("Tamaño",170)})
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name=pair.Key,HeaderText=pair.Key,Width=pair.Value,ReadOnly=true});
        grid.Columns["Tamaño"].HeaderCell.ToolTipText="Instalación o archivo, y datos locales por separado (no se suman). Estimado: declarado por Windows. ≥: medición parcial.";
        grid.Columns["Tamaño"].DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        grid.Columns.Add(new DataGridViewComboBoxColumn{Name="action",HeaderText="Acción",Width=158,FlatStyle=FlatStyle.Flat});
        foreach(DataGridViewColumn column in grid.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
        grid.EditingControlShowing+=delegate(object sender,DataGridViewEditingControlShowingEventArgs e){var list=e.Control as ComboBox;if(list!=null)theme.ApplyCombo(list);};
        grid.CurrentCellDirtyStateChanged+=delegate{if(!rebuildingGrid && operation==null && grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
        grid.CellValueChanged+=delegate{if(!rebuildingGrid && operation==null)Buttons();};
        grid.Columns["name"].DefaultCellStyle.Padding=new Padding(0,0,32,0);
        var menu=new ContextMenuStrip();var open=menu.Items.Add("Abrir ubicación");
        open.Click+=delegate{
            var item=(Item)menu.Tag;
            var paths=Discovery.Locations(item,grid.Rows.Cast<DataGridViewRow>().Select(row=>(Item)row.Tag));
            if(paths.Length==0){Studio.Notice(this,theme,"Windows registró el programa, pero no pude verificar una ruta local accesible. Puede estar protegida, haber cambiado o no estar publicada. Prueba buscar por el nombre del ejecutable con el barrido ampliado.","Ubicación no verificada");return;}
            if(paths.Length==1)OpenLocation(this,paths[0]);else Studio.Locations(this,theme,item.Name,paths);
        };
        Action<int> showMenu=index=>{
            if(index<0 || index>=grid.Rows.Count)return;
            menu.Tag=(Item)grid.Rows[index].Tag;
            var rect=grid.GetCellDisplayRectangle(2,index,true);menu.Show(grid,new Point(rect.Right-32,rect.Bottom));};
        grid.CellPainting+=delegate(object sender,DataGridViewCellPaintingEventArgs cell){
            if(cell.RowIndex<0||cell.ColumnIndex<0)return;
            bool selected=(cell.State&DataGridViewElementStates.Selected)!=0;
            var paintedBounds=Rectangle.Intersect(cell.CellBounds,cell.ClipBounds);
            if(Glass(grid,cell.Graphics,paintedBounds,false)){
                var bounds=cell.CellBounds;
                Tint(cell.Graphics,paintedBounds,selected?theme.Accent:Effects.Mix(theme.Card,theme.Accent,cell.RowIndex%2==0?.16:.25));
                var parts=cell.PaintParts & ~(DataGridViewPaintParts.Background|DataGridViewPaintParts.SelectionBackground);
                bool rim=Alpha==0 && grid.Columns[cell.ColumnIndex] is DataGridViewTextBoxColumn;
                if(rim)parts&=~DataGridViewPaintParts.ContentForeground;
                cell.Paint(cell.ClipBounds,parts);
                if(rim && (cell.PaintParts&DataGridViewPaintParts.ContentForeground)!=0){
                    var textBounds=bounds;
                    int left=cell.CellStyle.Padding.Left,right=cell.CellStyle.Padding.Right;
                    textBounds.X+=4+left;textBounds.Width=Math.Max(0,textBounds.Width-8-left-right);
                    var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|
                        (cell.CellStyle.WrapMode==DataGridViewTriState.True?TextFormatFlags.WordBreak:
                            TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                    if(textBounds.Width>0)SurfaceGrid.Outlining(cell.Graphics,Convert.ToString(cell.FormattedValue),cell.CellStyle.Font,textBounds,theme.Ink,flags,cell.ClipBounds);
                }
                if(selected&&Alpha==0){bounds.Inflate(-1,-1);if(bounds.Width>0&&bounds.Height>0)
                    using(var pen=new Pen(theme.Ink))cell.Graphics.DrawRectangle(pen,bounds);}
                cell.Handled=true;
            }
            if(cell.ColumnIndex!=2)return;if(!cell.Handled)cell.Paint(cell.ClipBounds,cell.PaintParts);
            var rect=cell.CellBounds;rect.X=rect.Right-32;rect.Width=30;
            var menuFlags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter;
            if(Alpha==0 && theme.ShowsBackground)SurfaceGrid.Outlining(cell.Graphics,"•••",grid.Font,rect,theme.Ink,menuFlags,cell.ClipBounds);
            else TextRenderer.DrawText(cell.Graphics,"•••",grid.Font,rect,theme.Ink,menuFlags);
            cell.Handled=true;};
        grid.CellMouseClick+=delegate(object sender,DataGridViewCellMouseEventArgs cell){if(cell.RowIndex>=0 && cell.ColumnIndex==2 &&
            (cell.Button==MouseButtons.Right || cell.X>=grid.Columns[2].Width-32))showMenu(cell.RowIndex);};
        grid.KeyDown+=delegate(object sender,KeyEventArgs key){if(key.Shift && key.KeyCode==Keys.F10 && grid.CurrentCell!=null){showMenu(grid.CurrentCell.RowIndex);key.Handled=true;}};
        Disposed+=delegate{menu.Dispose();timer.Dispose();animationTimer.Dispose();theme.Gradient.Dispose();if(frame!=null)frame.Dispose();if(raster!=null)raster.Dispose();};
        grid.SelectionChanged+=delegate{if(!rebuildingGrid && operation==null && grid.CurrentRow!=null && grid.CurrentRow.Tag is Item){var app=(Item)grid.CurrentRow.Tag;status.Text=Details(app);}};
        layout.Controls.Add(grid,0,2);
        status.AutoEllipsis=true;status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=Navy;
        status.Text="Escribe al menos dos caracteres para buscar.";
        layout.Controls.Add(status,0,3);
        var footer=new GlassTable{Dock=DockStyle.Fill,ColumnCount=3};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,132));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,122));
        progress.Anchor=AnchorStyles.Left|AnchorStyles.Right;progress.Visible=false;footer.Controls.Add(progress,0,0);
        execute.Text="Revisar plan";execute.Dock=DockStyle.Fill;execute.BackColor=Blue;execute.ForeColor=Color.White;execute.FlatStyle=FlatStyle.Flat;
        cancel.Text="Cancelar";cancel.Dock=DockStyle.Fill;footer.Controls.Add(execute,1,0);footer.Controls.Add(cancel,2,0);layout.Controls.Add(footer,0,4);
        signature.Text="Proyecto JUR4N / desarrollo asistido por IA";signature.Dock=DockStyle.Fill;
        signature.TextAlign=ContentAlignment.MiddleLeft;signature.AccessibleName=signature.Text;
        layout.Controls.Add(signature,0,5);
        search.Click+=async delegate{await SearchAsync();};execute.Click+=async delegate{await ExecuteAsync();};
        cancel.Click+=delegate{if(operation!=null){operation.Cancel();phase=cleaning?"Cancelando al terminar la operación en curso…":"Deteniendo búsqueda…";}else{foreach(DataGridViewRow row in grid.Rows)if(!row.Cells[0].ReadOnly)row.Cells[0].Value=false;status.Text="Selección cancelada.";Buttons();}};
        FormClosing+=delegate(object sender,FormClosingEventArgs args){if(operation!=null){operation.Cancel();args.Cancel=true;phase="Deteniendo la operación. Podrás cerrar al terminar.";}};AcceptButton=search;
        timer.Interval=100;timer.Tick+=delegate{if(operation==null)CheckPendingRemovals();if(operation!=null){status.Text=phase+(incoming.IsEmpty?"":" · Coincidencias encontradas: "+incoming.Count);progress.Invalidate();}UpdateAnimation();};
        animationTimer.Tick+=delegate{AnimationTick(header);};Activated+=delegate{UpdateAnimation();};VisibleChanged+=delegate{UpdateAnimation();};timer.Start();Buttons();StyleWindow();
    }
    internal void StyleWindow(){theme.Apply(this);if(theme.ShowsBackground)ClearPanels(Controls[0]);signature.ForeColor=theme.Ink;
        Frame();UpdateAnimation();Invalidate(true);}
    protected override void OnResize(EventArgs args){base.OnResize(args);if(theme!=null && theme.ShowsBackground && Controls.Count>0 && WindowState!=FormWindowState.Minimized)Frame();}
    static string Details(Item app){return String.Join("  ·  ",new[]{app.Publisher,app.Location,app.Package}.Where(s=>s!=""));}
    void Buttons(){
        execute.Enabled=operation==null && grid.Rows.Cast<DataGridViewRow>().Any(row=>Object.Equals(row.Cells[0].Value,true));
        search.Enabled=operation==null;advanced.Enabled=search.Enabled;disks.Enabled=search.Enabled;query.Enabled=search.Enabled;history.Enabled=operation==null&&lastResults!=null;historyList.Enabled=operation==null;
    }
    internal static string[] Choices(Item app){
        var actions=new List<string>();if(app.Data!="" || app.Temp!="")actions.Add(Engine.Actions[0]);if(app.CanReset)actions.Add(Engine.Actions[1]);
        if(app.CanRemove || app.CanReset)actions.Add(Engine.Actions[2]);
        return actions.Count==0?new[]{"Solo consulta"}:actions.ToArray();
    }
    void Drain(int limit){
        var results=new List<Item>();Item candidate;
        while(limit-->0 && incoming.TryDequeue(out candidate))results.Add(candidate);
        var rows=new List<DataGridViewRow>();
        foreach(Item app in results.OrderByDescending(item=>item.Score).ThenBy(item=>item.Name,StringComparer.CurrentCultureIgnoreCase)){
            var row=new DataGridViewRow();row.CreateCells(grid);row.Tag=app;row.Cells[0].Value=false;
            Image art=fallback;
            try{if(RegexLocal(app.Picture)&&File.Exists(app.Picture)){Engine.SafePath(app.Picture);using(var icon=Icon.ExtractAssociatedIcon(app.Picture)){if(icon!=null)art=new Bitmap(icon.ToBitmap(),24,24);}}}catch{}
            row.Cells[1].Value=art;row.Cells[2].Value=app.Name;row.Cells[3].Value=app.Score==100?"Exacta":app.Score>=90?"Parcial":"Parecida";
            row.Cells[4].Value=app.Source;UpdateSize(row,app);string[] choices=Choices(app);
            var combo=(DataGridViewComboBoxCell)row.Cells[6];combo.Items.AddRange(choices);combo.Value=choices[0];
            bool info=choices[0]=="Solo consulta";row.Cells[0].ReadOnly=info;combo.ReadOnly=info;
            if(info)row.DefaultCellStyle.ForeColor=theme.Muted;
            string hint=Details(app)+(info?"  ·  Sin método asociado de forma fiable.":"");
            foreach(DataGridViewCell cell in row.Cells)cell.ToolTipText=hint;
            if(pendingRemovals.Keys.Any(outcome=>SameInstallation(outcome.Job.App,app)))LockPendingRow(row);
            rows.Add(row);
        }
        if(rows.Count==0)return;
        rebuildingGrid=true;grid.SuspendLayout();
        try{grid.Rows.AddRange(rows.ToArray());}
        finally{grid.ResumeLayout();rebuildingGrid=false;}
    }
    static void UpdateSize(DataGridViewRow row,Item app){
        row.Cells[5].Value=app.DisplaySize;
        if(app.DataSize!="")row.Height=Math.Max(row.Height,row.DataGridView==null?40:row.DataGridView.Font.Height*2+8);
    }
    static bool SameInstallation(Item target,Item app){
        return Object.ReferenceEquals(target,app)
            || (target.Package!="" && String.Equals(target.Package,app.Package,StringComparison.OrdinalIgnoreCase))
            || (target.RegistryId!="" && target.Hive==app.Hive && target.View==app.View
                && String.Equals(target.RegistryId,app.RegistryId,StringComparison.OrdinalIgnoreCase));
    }
    static void LockPendingRow(DataGridViewRow row){
        row.Cells[0].Value=false;
        row.Cells[0].ReadOnly=true;row.Cells[6].ReadOnly=true;
        row.Cells[6].ToolTipText="Esperando la confirmación de Windows. No vuelvas a ejecutar el desinstalador.";
    }
    void RemoveVerifiedRows(Item target){
        var obsolete=grid.Rows.Cast<DataGridViewRow>().Where(row=>{
            var item=(Item)row.Tag;
            return SameInstallation(target,item) ||
                (item.Source=="Ejecutable" && RegexLocal(target.Location) && Path.GetDirectoryName(target.Location)!=null
                 && item.Location.StartsWith(target.Location.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)
                 && !File.Exists(item.Location));
        }).ToArray();
        if(obsolete.Length==0)return;
        rebuildingGrid=true;
        try{
            if(grid.CurrentRow!=null && obsolete.Contains(grid.CurrentRow))grid.CancelEdit();
            foreach(var row in obsolete){
                var art=row.Cells[1].Value as Image;grid.Rows.Remove(row);
                if(art!=null && art!=fallback)art.Dispose();
            }
        }finally{rebuildingGrid=false;}
        Buttons();
    }
    void CheckPendingRemovals(){
        var now=DateTime.UtcNow;
        if(pendingRemovals.Count==0 || now<nextRemovalCheck)return;
        nextRemovalCheck=now.AddSeconds(1);
        foreach(var pair in pendingRemovals.ToArray()){
            var outcome=pair.Key;var app=outcome.Job.App;
            if(Engine.RegistrationGone(app)){
                outcome.State="Desinstalada";outcome.Note="Windows ya no registra esta instalación.";
                pendingRemovals.Remove(outcome);
                RemoveVerifiedRows(app);
                log.Record(new[]{outcome},after:Studio.Space());
                status.Text=app.Name+" se desinstaló. Lista actualizada.";
            }else if(now>=pair.Value){
                pendingRemovals.Remove(outcome);
                outcome.Note="No se confirmó la retirada del registro dentro del tiempo de espera. Comprueba si el desinstalador sigue abierto antes de volver a intentarlo.";
                log.Record(new[]{outcome});
                foreach(DataGridViewRow row in grid.Rows)if(SameInstallation(app,(Item)row.Tag)){
                    bool info=Choices((Item)row.Tag)[0]=="Solo consulta";
                    row.Cells[0].ReadOnly=info;row.Cells[6].ReadOnly=info;row.Cells[6].ToolTipText=Details((Item)row.Tag);
                }
            }
        }
    }
    static bool RegexLocal(string path){return !String.IsNullOrEmpty(path) && path.Length>=3 && path[1]==':' && path[2]=='\\';}
    internal static void OpenLocation(Form owner,string path){
        try{
            Engine.SafePath(path);
            bool file=File.Exists(path);
            if(!file && !Directory.Exists(path))throw new IOException("La ruta ya no está disponible.");
            string shell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(shell,(file?"/select,":"")+"\""+path+"\""){UseShellExecute=false});
        }catch(Exception ex){Studio.Notice(owner,((owner as Window)!=null?(owner as Window).theme:new Theme()),ex.Message,"No se pudo abrir la ubicación");}
    }
    internal static string SearchSummary(int count,string issue,bool stopped){
        string result=count==0?(stopped?"No se encontraron coincidencias antes de detener la búsqueda.":"No se encontraron coincidencias. Prueba otro nombre o amplía la búsqueda."):count==1?"1 coincidencia.":count+" coincidencias.";
        if(stopped)result+=" Búsqueda detenida.";
        if(!String.IsNullOrWhiteSpace(issue))result+=" "+issue.Trim();
        if(count>0)result+=" Marca las filas que quieras procesar.";
        return result;
    }
    void Start(bool changes){cleaning=changes;operation=new CancellationTokenSource();progress.Visible=true;grid.Enabled=!changes;Buttons();}
    void Finish(){operation.Dispose();operation=null;progress.Visible=false;grid.Enabled=true;Buttons();}
    async Task SearchAsync(){
        string term=query.Text.Trim();if(term.Length<2){status.Text="Escribe al menos dos caracteres.";query.Focus();return;}
        if(operation!=null)return;bool deep=disks.Checked;
        cancel.Focus();
        rebuildingGrid=true;grid.SuspendLayout();
        try{
            grid.CancelEdit();
            foreach(DataGridViewRow row in grid.Rows){var art=row.Cells[1].Value as Image;if(art!=null && art!=fallback)art.Dispose();}
            grid.Rows.Clear();
        }finally{grid.ResumeLayout();rebuildingGrid=false;}
        phase="Preparando búsqueda…";Start(false);grid.Enabled=false;
        var token=operation.Token;string issue="";bool stopped=false;
        try{await Task.Run(delegate{
            Action<Item> found=app=>{if(filters.Accept(app)){Engine.Measure(app,token);app.DataSize=Engine.MeasureData(app,token);incoming.Enqueue(app);}};
            var scanned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(filters.Origin==0||filters.Origin==3)foreach(var group in Discovery.Priority()){
                phase=group.Key;
                foreach(string root in group.Value){
                    token.ThrowIfCancellationRequested();
                    if(!String.IsNullOrEmpty(root) && Directory.Exists(root) && (filters.Drive==""||String.Equals(filters.Drive,Path.GetPathRoot(root),StringComparison.OrdinalIgnoreCase)))
                        Engine.Disk(root,term,found,token,msg=>phase=group.Key+" · "+msg,group.Key.StartsWith("3")?4:2,scanned);
                }
            }
            phase="4 de 6 · Consultando aplicaciones registradas…";
            if((filters.Origin==0||filters.Origin==1) && Engine.Installed(term,found,token)>0)issue="Algunas claves de Windows resultaron inaccesibles. ";
            phase="5 de 6 · Consultando paquetes de Windows…";
            try{if(filters.Origin==0||filters.Origin==2)Engine.Packages(term,found,token);}catch(OperationCanceledException){throw;}catch(Exception ex){issue+=ex.Message+" ";}
            if(deep && (filters.Origin==0||filters.Origin==3))foreach(var drive in DriveInfo.GetDrives().OrderBy(d=>d.Name,StringComparer.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();
                if((filters.Drive==""||filters.Drive==drive.Name)&&(drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable)&&drive.IsReady)
                    Engine.Disk(drive.RootDirectory.FullName,term,found,token,msg=>phase="6 de 6 · "+msg,Int32.MaxValue,scanned);
            }
        });}catch(OperationCanceledException){stopped=true;}catch(Exception ex){issue+=ex.Message;}
        try{Drain(Int32.MaxValue);}finally{Finish();}
        query.Focus();status.Text=SearchSummary(grid.Rows.Count,issue,stopped);
    }
    internal static string Describe(Item app,int action){
        string data=app.Package!=""?"Datos del paquete de tu cuenta: "+app.Package:app.Data;
        if(action==0)return app.Temp!=""?"Archivos temporales del paquete en "+app.Temp:"Solo carpetas de caché reconocidas dentro de "+app.Data+". Se conservan sesión, configuración, datos sin conexión y otros archivos fuera de ese alcance.";
        string warning="Se borrarán perfiles, sesiones, ajustes y archivos de usuario guardados dentro de este ámbito: "+data;
        if(app.Spotify && app.Package=="")warning="Alcance de restauración local de Spotify: Browser\\Cache\\Cache_Data, Data y Storage dentro de "+app.Data+" y perfiles en "+app.AccountFolder+". Se respetarán las exclusiones elegidas y las ubicaciones personalizadas quedan fuera.";
        if(action==1)return warning;
        string method=app.Package!=""?"Windows / "+app.Package:app.Msi!=""?"Windows Installer / "+app.Msi:app.Command;
        return (method==""?"Sin desinstalador disponible.":"Desinstalador: "+method)+(app.CanReset?"\r\nSi la desinstalación falla o falta, se intentará restaurar y se indicará en el Informe. "+warning:"\r\nSin restauración disponible.");
    }
    async Task ExecuteAsync(){
        if(operation!=null)return;grid.EndEdit();
        var plan=grid.Rows.Cast<DataGridViewRow>().Where(row=>Object.Equals(row.Cells[0].Value,true)).Select(row=>new Job{App=(Item)row.Tag,Requested=Array.IndexOf(Engine.Actions,Convert.ToString(row.Cells[6].Value))}).Where(entry=>entry.Requested>=0).ToArray();
        if(plan.Length==0)return;
        foreach(var job in plan)if(!Studio.Protect(this,theme,job))return;
        var previews=new List<Outcome>();
        phase="Calculando vista previa sin cambiar archivos…";
        Start(false);var previewToken=operation.Token;
        try{
            foreach(var entry in plan){
                previewToken.ThrowIfCancellationRequested();
                var draft=new Outcome{Job=entry,Simulation=true};
                try{draft.Note=await Task.Run(()=>Engine.Run(draft,previewToken));}
                catch(OperationCanceledException){throw;}
                catch(Exception ex){draft.State="Fallida";draft.Note=ex.GetBaseException().Message;}
                previews.Add(draft);
            }
            previewToken.ThrowIfCancellationRequested();
        }catch(OperationCanceledException){status.Text="Vista previa cancelada. No se modificaron archivos.";return;}
        finally{Finish();}
        string preview=String.Join("\r\n\r\n────────────\r\n\r\n",previews.Select(DescribePreview));
        simulatePlan=false;
        if(!Report("Revisar "+plan.Length+" acciones",preview,true)){status.Text="Plan cancelado. No se modificaron archivos.";return;}
        if(simulatePlan){
            lastBefore=Studio.Space();lastAfter=lastBefore;lastResults=previews;
            foreach(DataGridViewRow row in grid.Rows)if(!row.Cells[0].ReadOnly)row.Cells[0].Value=false;
            Studio.Results(this,theme,lastResults,lastBefore,lastAfter);
            status.Text="Simulación terminada. El detalle está disponible en Informe.";Buttons();return;
        }
        Start(true);var token=operation.Token;var results=new List<Outcome>();lastBefore=Studio.Space();
        try{foreach(var entry in plan){
            var result=new Outcome{Job=entry,Simulation=simulatePlan};results.Add(result);
            if(token.IsCancellationRequested){result.State="Cancelada";result.Note="Cancelada antes de empezar.";continue;}
            phase=String.Format("{0} de {1}  ·  {2}",results.Count,plan.Length,entry.App.Name);
            try{result.Note=await Task.Run(()=>Engine.Run(result,token));}
            catch(OperationCanceledException){result.State="Cancelada";result.Note="Interrumpida. Se conservan los cambios ya realizados.";}
            catch(Exception ex){result.State=result.Files>0?"Parcial":"Fallida";result.Note=ex.GetBaseException().Message;}
            if(result.State=="Desinstalada")RemoveVerifiedRows(entry.App);
            else if(result.State=="Por verificar" && entry.App.RegistryId!=""){
                pendingRemovals[result]=DateTime.UtcNow.AddMinutes(2);
                result.Note="El desinstalador terminó con código 0. ClearDesk comprobará durante dos minutos si Windows retira el registro.";
                foreach(DataGridViewRow row in grid.Rows)if(SameInstallation(entry.App,(Item)row.Tag))LockPendingRow(row);
            }else if(entry.Requested!=2 || entry.Effective!=2 || result.Counted || result.State=="Alternativa"){
                phase="Actualizando tamaño de "+entry.App.Name+"…";
                var measured=await Task.Run(()=>{
                    Engine.Measure(entry.App,CancellationToken.None,true);
                    return Engine.MeasureData(entry.App,CancellationToken.None);
                });
                foreach(DataGridViewRow row in grid.Rows)if(SameInstallation(entry.App,(Item)row.Tag)){
                    var item=(Item)row.Tag;item.DataSize=measured;item.Size=entry.App.Size;UpdateSize(row,item);
                }
            }
        }}finally{Finish();}
        foreach(DataGridViewRow row in grid.Rows)if(!row.Cells[0].ReadOnly)row.Cells[0].Value=false;
        lastAfter=Studio.Space();lastResults=results;log.Record(results,lastBefore,lastAfter);Studio.Results(this,theme,results,lastBefore,lastAfter);
        status.Text="Ejecución terminada. El detalle está disponible en Informe."+ (log.Warning!=""?" "+log.Warning:"");Buttons();
    }
    internal static string DescribePreview(Outcome row){
        return row.Job.App.Name+"  —  "+Engine.Actions[row.Job.Effective]+"\r\n"+row.Job.Scope()+"\r\n\r\n"+row.Note+
          (row.Counted?"\r\nTamaño estimado: "+Engine.Format(row.Bytes)+" · Exclusiones seleccionadas: "+row.Protected+" · Incidencias: "+row.Skipped:"")+
          (row.Candidates.Count>0?"\r\n\r\nRutas candidatas ("+row.Candidates.Count+" de "+row.Files+"):\r\n"+String.Join("\r\n",row.Candidates):"")+
          (row.Exclusions.Count>0?"\r\n\r\nRutas excluidas (muestra):\r\n"+String.Join("\r\n",row.Exclusions):"")+
          (row.Issues.Count>0?"\r\n\r\nIncidencias (muestra):\r\n"+String.Join("\r\n",row.Issues):"");
    }
    bool Report(string title,string text,bool confirm){
        using(var dialog=new Form{Text=title,Icon=Icon,Font=Font,Size=new Size(720,470),MinimumSize=new Size(420,280),StartPosition=FormStartPosition.CenterParent}){
            var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=text,BackColor=Color.White};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=48,Padding=new Padding(4)};
            var close=new MotionButton{Text=confirm?"Cancelar":"Cerrar",AutoSize=true,DialogResult=DialogResult.Cancel};bar.Controls.Add(close);dialog.CancelButton=close;
            if(confirm){
                bar.Controls.Add(new MotionButton{Text="Confirmar y aplicar",AutoSize=true,DialogResult=DialogResult.OK});
                var dry=new MotionButton{Text="Simular sin borrar",AutoSize=true,DialogResult=DialogResult.OK};
                dry.Click+=delegate{simulatePlan=true;};bar.Controls.Add(dry);
            }
            else{var save=new MotionButton{Text="Guardar registro…",AutoSize=true};bar.Controls.Add(save);save.Click+=delegate{using(var chooser=new SaveFileDialog{Filter="Texto (*.txt)|*.txt",FileName="ClearDesk - resultado.txt"})if(chooser.ShowDialog(dialog)==DialogResult.OK)try{File.WriteAllText(chooser.FileName,text);}catch(Exception ex){Studio.Notice(dialog,theme,ex.Message);}};}
            dialog.Controls.Add(body);dialog.Controls.Add(bar);dialog.AcceptButton=close;theme.Apply(dialog);return dialog.ShowDialog(this)==DialogResult.OK;
        }
    }
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Window{WindowState=FormWindowState.Maximized});}
}
}

