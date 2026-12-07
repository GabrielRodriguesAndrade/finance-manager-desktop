type PrimitiveCell = string | number;
export type FormulaCell = { formula: string; value?: PrimitiveCell };
type CellValue = PrimitiveCell | FormulaCell;

export type DashboardExport = {
  title: string;
  subtitle: string;
  income: FormulaCell;
  expense: FormulaCell;
  balance: FormulaCell;
  margin: FormulaCell;
  largestCategory: string;
  mostUsedCard: string;
  openInvoices: number;
  activeGoals: number;
  daily: { label: string; income: number; expense: number }[];
  categories: { label: string; value: number }[];
};

export type WorkbookSheet = {
  name: string;
  rows: CellValue[][];
  dashboard?: DashboardExport;
  currencyColumns?: number[];
  percentColumns?: number[];
  dateColumns?: number[];
  columnWidths?: number[];
  freezeHeader?: boolean;
  autoFilter?: boolean;
  statusColumn?: number;
};

type ArchiveFile = { name: string; content: string | Uint8Array };
const encoder = new TextEncoder();

function xml(value: PrimitiveCell) {
  return String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;').replaceAll("'", '&apos;');
}
function formulaCell(value: CellValue): value is FormulaCell { return typeof value === 'object'; }
function dashboardDaily(data: DashboardExport) {
  return data.daily.length ? data.daily : [{ label: 'Sem dados', income: 0, expense: 0 }];
}
function dashboardCategories(data: DashboardExport) {
  return data.categories.length ? data.categories : [{ label: 'Sem despesas confirmadas', value: 0 }];
}
function columnName(index: number) {
  let value = index + 1, name = '';
  while (value > 0) { value--; name = String.fromCharCode(65 + value % 26) + name; value = Math.floor(value / 26); }
  return name;
}
function cell(reference: string, value: CellValue, style = 0) {
  if (formulaCell(value)) {
    const cached = value.value ?? 0;
    return typeof cached === 'number' ? `<c r="${reference}" s="${style}"><f>${xml(value.formula)}</f><v>${cached}</v></c>` : `<c r="${reference}" s="${style}" t="str"><f>${xml(value.formula)}</f><v>${xml(cached)}</v></c>`;
  }
  return typeof value === 'number' ? `<c r="${reference}" s="${style}"><v>${value}</v></c>` : `<c r="${reference}" s="${style}" t="inlineStr"><is><t>${xml(value)}</t></is></c>`;
}

function standardWorksheet(sheet: WorkbookSheet) {
  const currency = new Set(sheet.currencyColumns ?? []), percent = new Set(sheet.percentColumns ?? []), dates = new Set(sheet.dateColumns ?? []);
  const lastColumn = columnName(Math.max(0, ...sheet.rows.map(row => row.length - 1)));
  const cols = sheet.columnWidths?.length ? `<cols>${sheet.columnWidths.map((width, index) => `<col min="${index + 1}" max="${index + 1}" width="${width}" customWidth="1"/>`).join('')}</cols>` : '';
  const view = sheet.freezeHeader ? '<sheetViews><sheetView workbookViewId="0" showGridLines="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>' : '<sheetViews><sheetView workbookViewId="0" showGridLines="0"/></sheetViews>';
  const rows = sheet.rows.map((row, rowIndex) => `<row r="${rowIndex + 1}" ht="${rowIndex === 0 ? 30 : 20}" customHeight="1">${row.map((value, columnIndex) => {
    let style = rowIndex === 0 ? 1 : currency.has(columnIndex) ? 2 : percent.has(columnIndex) ? 3 : dates.has(columnIndex) ? 4 : 0;
    if (rowIndex > 0 && rowIndex % 2 === 0) style = currency.has(columnIndex) ? 13 : percent.has(columnIndex) ? 14 : dates.has(columnIndex) ? 15 : 12;
    if (sheet.statusColumn === columnIndex && rowIndex > 0) style = String(formulaCell(value) ? value.value ?? '' : value).toUpperCase() === 'OK' ? 16 : 17;
    return cell(`${columnName(columnIndex)}${rowIndex + 1}`, value, style);
  }).join('')}</row>`).join('');
  const filter = sheet.autoFilter && sheet.rows.length ? `<autoFilter ref="A1:${lastColumn}${sheet.rows.length}"/>` : '';
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">${view}<sheetFormatPr defaultRowHeight="20"/>${cols}<sheetData>${rows}</sheetData>${filter}<pageMargins left="0.3" right="0.3" top="0.5" bottom="0.5" header="0.2" footer="0.2"/></worksheet>`;
}

function dashboardWorksheet(data: DashboardExport) {
  const dailyData = dashboardDaily(data), categoryData = dashboardCategories(data);
  const rows = [
    `<row r="1" ht="36" customHeight="1">${cell('A1', data.title, 5)}</row>`, '<row r="2" ht="36" customHeight="1"/>',
    `<row r="3" ht="24" customHeight="1">${cell('A3', data.subtitle, 6)}</row>`, '<row r="4" ht="12" customHeight="1"/>',
    `<row r="5" ht="30" customHeight="1">${cell('A5', 'Indicador', 1)}${cell('B5', 'Valor', 1)}${cell('D5', 'Destaque', 1)}${cell('E5', 'Resultado', 1)}</row>`
  ];
  const summary: CellValue[][] = [
    ['Receitas confirmadas', data.income, 'Maior categoria de despesa', data.largestCategory],
    ['Despesas confirmadas', data.expense, 'Cartão mais usado', data.mostUsedCard],
    ['Resultado do período', data.balance, 'Faturas abertas', data.openInvoices],
    ['Margem sobre receitas', data.margin, 'Metas ativas', data.activeGoals]
  ];
  summary.forEach((values, index) => { const row = index + 6; rows.push(`<row r="${row}" ht="22" customHeight="1">${cell(`A${row}`, values[0], 7)}${cell(`B${row}`, values[1], index === 3 ? 9 : 8)}${cell(`D${row}`, values[2], 7)}${cell(`E${row}`, values[3], typeof values[3] === 'number' ? 10 : 7)}</row>`); });
  for (let row = 10; row <= 28; row++) rows.push(`<row r="${row}"/>`);
  rows.push(`<row r="29" ht="24" customHeight="1">${cell('A29', 'Dados dos gráficos — permanecem visíveis caso o Excel desative os objetos gráficos', 6)}</row>`);
  rows.push(`<row r="30" ht="12" customHeight="1"/>`);
  rows.push(`<row r="31" ht="26" customHeight="1">${cell('A31', 'Dia', 1)}${cell('B31', 'Receitas', 1)}${cell('C31', 'Despesas', 1)}${cell('N31', 'Categoria', 1)}${cell('O31', 'Total', 1)}</row>`);
  for (let index = 0; index < Math.max(dailyData.length, categoryData.length); index++) {
    const row = index + 32, daily = dailyData[index], category = categoryData[index];
    rows.push(`<row r="${row}" ht="20" customHeight="1">${daily ? `${cell(`A${row}`, daily.label)}${cell(`B${row}`, daily.income, 2)}${cell(`C${row}`, daily.expense, 2)}` : ''}${category ? `${cell(`N${row}`, category.label)}${cell(`O${row}`, category.value, 2)}` : ''}</row>`);
  }
  const lastRow = Math.max(dailyData.length, categoryData.length) + 31;
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><dimension ref="A1:P${lastRow}"/><sheetViews><sheetView workbookViewId="0" showGridLines="0"><selection activeCell="A1" sqref="A1"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight="20"/><cols><col min="1" max="1" width="28" customWidth="1"/><col min="2" max="2" width="18" customWidth="1"/><col min="3" max="3" width="18" customWidth="1"/><col min="4" max="4" width="26" customWidth="1"/><col min="5" max="5" width="26" customWidth="1"/><col min="6" max="13" width="12" customWidth="1"/><col min="14" max="14" width="28" customWidth="1"/><col min="15" max="16" width="18" customWidth="1"/></cols><sheetData>${rows.join('')}</sheetData><mergeCells count="3"><mergeCell ref="A1:P2"/><mergeCell ref="A3:P3"/><mergeCell ref="A29:P29"/></mergeCells><drawing r:id="rId1"/><pageMargins left="0.2" right="0.2" top="0.4" bottom="0.4" header="0.2" footer="0.2"/></worksheet>`;
}

function cache(values: PrimitiveCell[], numeric: boolean) {
  return `<c:${numeric ? 'numCache' : 'strCache'}><c:ptCount val="${values.length}"/>${values.map((value, index) => `<c:pt idx="${index}"><c:v>${xml(value)}</c:v></c:pt>`).join('')}</c:${numeric ? 'numCache' : 'strCache'}>`;
}
function axes(categoryId: number, valueId: number) {
  return `<c:catAx><c:axId val="${categoryId}"/><c:scaling><c:orientation val="minMax"/></c:scaling><c:delete val="0"/><c:axPos val="b"/><c:tickLblPos val="nextTo"/><c:crossAx val="${valueId}"/><c:crosses val="autoZero"/><c:auto val="1"/><c:lblAlgn val="ctr"/><c:lblOffset val="100"/></c:catAx><c:valAx><c:axId val="${valueId}"/><c:scaling><c:orientation val="minMax"/></c:scaling><c:delete val="0"/><c:axPos val="l"/><c:majorGridlines/><c:numFmt formatCode="&quot;R$&quot; #,##0" sourceLinked="0"/><c:tickLblPos val="nextTo"/><c:crossAx val="${categoryId}"/><c:crosses val="autoZero"/><c:crossBetween val="between"/></c:valAx>`;
}
function chartDocument(title: string, plot: string, legend = true) {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><c:chartSpace xmlns:c="http://schemas.openxmlformats.org/drawingml/2006/chart" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><c:lang val="pt-BR"/><c:chart><c:title><c:tx><c:rich><a:bodyPr/><a:lstStyle/><a:p><a:r><a:rPr lang="pt-BR" sz="1400"/><a:t>${xml(title)}</a:t></a:r></a:p></c:rich></c:tx><c:layout/><c:overlay val="0"/></c:title><c:plotArea><c:layout/>${plot}</c:plotArea>${legend ? '<c:legend><c:legendPos val="b"/><c:layout/><c:overlay val="0"/></c:legend>' : ''}<c:plotVisOnly val="1"/><c:dispBlanksAs val="gap"/></c:chart></c:chartSpace>`;
}
function lineChart(data: DashboardExport) {
  const daily = dashboardDaily(data), labels = daily.map(item => item.label), last = daily.length + 31;
  const series = [
    { name: 'Receitas', col: 'B', color: '0F766E', values: daily.map(item => item.income) },
    { name: 'Despesas', col: 'C', color: 'F97316', values: daily.map(item => item.expense) }
  ].map((entry, index) => `<c:ser><c:idx val="${index}"/><c:order val="${index}"/><c:tx><c:v>${entry.name}</c:v></c:tx><c:spPr><a:ln w="28575"><a:solidFill><a:srgbClr val="${entry.color}"/></a:solidFill></a:ln></c:spPr><c:cat><c:strRef><c:f>'Dashboard'!$A$32:$A$${last}</c:f>${cache(labels, false)}</c:strRef></c:cat><c:val><c:numRef><c:f>'Dashboard'!$${entry.col}$32:$${entry.col}$${last}</c:f>${cache(entry.values, true)}</c:numRef></c:val></c:ser>`).join('');
  return chartDocument('Receitas e despesas por dia (R$)', `<c:lineChart><c:grouping val="standard"/><c:varyColors val="0"/>${series}<c:marker val="0"/><c:axId val="101"/><c:axId val="102"/></c:lineChart>${axes(101, 102)}`);
}
function categoryChart(data: DashboardExport) {
  const categories = dashboardCategories(data), labels = categories.map(item => item.label), values = categories.map(item => item.value), last = categories.length + 31;
  const plot = `<c:barChart><c:barDir val="col"/><c:grouping val="clustered"/><c:varyColors val="0"/><c:ser><c:idx val="0"/><c:order val="0"/><c:tx><c:v>Despesas</c:v></c:tx><c:spPr><a:solidFill><a:srgbClr val="176B87"/></a:solidFill></c:spPr><c:cat><c:strRef><c:f>'Dashboard'!$N$32:$N$${last}</c:f>${cache(labels, false)}</c:strRef></c:cat><c:val><c:numRef><c:f>'Dashboard'!$O$32:$O$${last}</c:f>${cache(values, true)}</c:numRef></c:val></c:ser><c:axId val="201"/><c:axId val="202"/></c:barChart>${axes(201, 202)}`;
  return chartDocument('Gastos confirmados por categoria (R$)', plot, false);
}
function drawingXml() {
  const anchor = (id: number, from: number, to: number, rel: number) => `<xdr:twoCellAnchor><xdr:from><xdr:col>${from}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>10</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:to><xdr:col>${to}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>27</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to><xdr:graphicFrame macro=""><xdr:nvGraphicFramePr><xdr:cNvPr id="${id}" name="Gráfico ${id}"/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr><xdr:xfrm/><a:graphic xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/chart"><c:chart xmlns:c="http://schemas.openxmlformats.org/drawingml/2006/chart" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" r:id="rId${rel}"/></a:graphicData></a:graphic></xdr:graphicFrame><xdr:clientData/></xdr:twoCellAnchor>`;
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><xdr:wsDr xmlns:xdr="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing">${anchor(2, 0, 8, 1)}${anchor(3, 8, 16, 2)}</xdr:wsDr>`;
}

function crc32(bytes: Uint8Array) { let crc = 0xffffffff; for (const byte of bytes) { crc ^= byte; for (let bit = 0; bit < 8; bit++) crc = (crc >>> 1) ^ (0xedb88320 & -(crc & 1)); } return (crc ^ 0xffffffff) >>> 0; }
function uint16(value: number) { return new Uint8Array([value & 255, value >>> 8 & 255]); }
function uint32(value: number) { return new Uint8Array([value & 255, value >>> 8 & 255, value >>> 16 & 255, value >>> 24 & 255]); }
function zip(files: ArchiveFile[]) {
  const localParts: Uint8Array[] = [], centralParts: Uint8Array[] = []; let offset = 0;
  for (const file of files) {
    const name = encoder.encode(file.name), data = typeof file.content === 'string' ? encoder.encode(file.content) : file.content, checksum = crc32(data);
    const local = new Uint8Array([...uint32(0x04034b50), ...uint16(20), ...uint16(0), ...uint16(0), ...uint16(0), ...uint16(0), ...uint32(checksum), ...uint32(data.length), ...uint32(data.length), ...uint16(name.length), ...uint16(0), ...name]);
    localParts.push(local, data);
    centralParts.push(new Uint8Array([...uint32(0x02014b50), ...uint16(20), ...uint16(20), ...uint16(0), ...uint16(0), ...uint16(0), ...uint16(0), ...uint32(checksum), ...uint32(data.length), ...uint32(data.length), ...uint16(name.length), ...uint16(0), ...uint16(0), ...uint16(0), ...uint16(0), ...uint32(0), ...uint32(offset), ...name]));
    offset += local.length + data.length;
  }
  const centralSize = centralParts.reduce((sum, part) => sum + part.length, 0), end = new Uint8Array([...uint32(0x06054b50), ...uint16(0), ...uint16(0), ...uint16(files.length), ...uint16(files.length), ...uint32(centralSize), ...uint32(offset), ...uint16(0)]), parts = [...localParts, ...centralParts, end], archive = new Uint8Array(parts.reduce((sum, part) => sum + part.length, 0));
  let position = 0; for (const part of parts) { archive.set(part, position); position += part.length; }
  return new Blob([archive.buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
}

export function createWorkbookBlob(sheets: WorkbookSheet[]) {
  const dashboardIndex = sheets.findIndex(sheet => sheet.dashboard), dashboard = dashboardIndex >= 0 ? sheets[dashboardIndex].dashboard : undefined;
  const overrides = sheets.map((_, index) => `<Override PartName="/xl/worksheets/sheet${index + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>`).join('');
  const drawings = dashboard ? '<Override PartName="/xl/drawings/drawing1.xml" ContentType="application/vnd.openxmlformats-officedocument.drawing+xml"/><Override PartName="/xl/charts/chart1.xml" ContentType="application/vnd.openxmlformats-officedocument.drawingml.chart+xml"/><Override PartName="/xl/charts/chart2.xml" ContentType="application/vnd.openxmlformats-officedocument.drawingml.chart+xml"/>' : '';
  const contentTypes = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>${overrides}${drawings}</Types>`;
  const rootRels = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>';
  const workbook = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>${sheets.map((sheet, index) => `<sheet name="${xml(sheet.name.slice(0, 31))}" sheetId="${index + 1}" r:id="rId${index + 1}"/>`).join('')}</sheets></workbook>`;
  const workbookRels = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">${sheets.map((_, index) => `<Relationship Id="rId${index + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet${index + 1}.xml"/>`).join('')}<Relationship Id="rId${sheets.length + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>`;
  const styles = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="3"><numFmt numFmtId="164" formatCode="&quot;R$&quot; #,##0.00;[Red](&quot;R$&quot; #,##0.00);-"/><numFmt numFmtId="165" formatCode="0.0%;[Red](0.0%);-"/><numFmt numFmtId="166" formatCode="dd/mm/yyyy"/></numFmts><fonts count="4"><font><sz val="11"/><name val="Aptos"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Aptos"/></font><font><b/><sz val="20"/><color rgb="FFFFFFFF"/><name val="Aptos Display"/></font><font><i/><sz val="11"/><color rgb="FF64748B"/><name val="Aptos"/></font></fonts><fills count="7"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0F766E"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FF063337"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEAF6F4"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFF8FAFB"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFDCFCE7"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFFEE2E2"/></patternFill></fill></fills><borders count="2"><border/><border><bottom style="thin"><color rgb="FFDDE5E8"/></bottom></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="18"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="1" borderId="0" xfId="0" applyFont="1" applyFill="1"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="165" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="166" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="2" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/><xf numFmtId="0" fontId="3" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"/><xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1"/><xf numFmtId="164" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1" applyNumberFormat="1"/><xf numFmtId="165" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1" applyNumberFormat="1"/><xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1"/><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="0" fillId="3" borderId="0" xfId="0" applyFill="1"/><xf numFmtId="164" fontId="0" fillId="3" borderId="0" xfId="0" applyFill="1" applyNumberFormat="1"/><xf numFmtId="165" fontId="0" fillId="3" borderId="0" xfId="0" applyFill="1" applyNumberFormat="1"/><xf numFmtId="166" fontId="0" fillId="3" borderId="0" xfId="0" applyFill="1" applyNumberFormat="1"/><xf numFmtId="0" fontId="0" fillId="5" borderId="0" xfId="0" applyFill="1"/><xf numFmtId="0" fontId="0" fillId="6" borderId="0" xfId="0" applyFill="1"/></cellXfs></styleSheet>';
  const files: ArchiveFile[] = [{ name: '[Content_Types].xml', content: contentTypes }, { name: '_rels/.rels', content: rootRels }, { name: 'xl/workbook.xml', content: workbook }, { name: 'xl/_rels/workbook.xml.rels', content: workbookRels }, { name: 'xl/styles.xml', content: styles }, ...sheets.map((sheet, index) => ({ name: `xl/worksheets/sheet${index + 1}.xml`, content: sheet.dashboard ? dashboardWorksheet(sheet.dashboard) : standardWorksheet(sheet) }))];
  if (dashboard) files.push(
    { name: `xl/worksheets/_rels/sheet${dashboardIndex + 1}.xml.rels`, content: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing" Target="../drawings/drawing1.xml"/></Relationships>' },
    { name: 'xl/drawings/drawing1.xml', content: drawingXml() },
    { name: 'xl/drawings/_rels/drawing1.xml.rels', content: '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart" Target="../charts/chart1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart" Target="../charts/chart2.xml"/></Relationships>' },
    { name: 'xl/charts/chart1.xml', content: lineChart(dashboard) }, { name: 'xl/charts/chart2.xml', content: categoryChart(dashboard) }
  );
  return zip(files);
}

export function downloadWorkbook(fileName: string, sheets: WorkbookSheet[]) {
  const url = URL.createObjectURL(createWorkbookBlob(sheets));
  const link = document.createElement('a'); link.href = url; link.download = fileName; link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
