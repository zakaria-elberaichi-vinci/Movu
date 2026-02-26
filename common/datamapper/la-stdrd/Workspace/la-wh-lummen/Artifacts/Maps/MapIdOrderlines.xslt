<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="2.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  exclude-result-prefixes="xs">


  <xsl:output method="text" encoding="UTF-8" />
  <xsl:strip-space elements="*"/>

  <xsl:function name="f:json-escape" as="xs:string"
    xmlns:f="urn:fun">
    <xsl:param name="s" as="xs:string?"/>
    <xsl:variable name="v" select="string($s)"/>
    <xsl:sequence select="
      replace(
        replace(
          replace(
            replace(
              replace($v, '\\', '\\\\'),
            '&quot;', '\\&quot;'),
          '&#x0D;', ''),
        '&#x0A;', '\\n'),
      '&#x09;', '\\t')
    "/>
  </xsl:function>

  <xsl:function name="f:q" as="xs:string" xmlns:f="urn:fun">
    <xsl:param name="s" as="xs:string?"/>
    <xsl:sequence select="concat('&quot;', f:json-escape($s), '&quot;')"/>
  </xsl:function>

  <xsl:function name="f:null-or-q" as="xs:string" xmlns:f="urn:fun">
    <xsl:param name="s" as="xs:string?"/>
    <xsl:sequence select="if (normalize-space(string($s)) = '') then 'null' else f:q($s)"/>
  </xsl:function>

  <!-- Remove leading zeros (for MATNR) -->
  <xsl:function name="f:strip-leading-zeros" as="xs:string" xmlns:f="urn:fun">
    <xsl:param name="s" as="xs:string?"/>
    <xsl:variable name="t" select="normalize-space(string($s))"/>
    <xsl:sequence select="if ($t = '') then '' else replace($t, '^0+', '')"/>
  </xsl:function>

  <xsl:function name="f:sap-dt-to-isoz" as="xs:string?" xmlns:f="urn:fun">
    <xsl:param name="sapDate" as="xs:string?"/>
    <xsl:param name="sapTime" as="xs:string?"/>

    <xsl:variable name="d" select="normalize-space(string($sapDate))"/>
    <xsl:variable name="t0" select="normalize-space(string($sapTime))"/>

    <xsl:choose>
      <xsl:when test="$d = '' or $d = '00000000'">
        <xsl:sequence select="()"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:variable name="yyyy" select="substring($d,1,4)"/>
        <xsl:variable name="mm"   select="substring($d,5,2)"/>
        <xsl:variable name="dd"   select="substring($d,7,2)"/>

        <xsl:variable name="t" select="if ($t0 = '') then '000000' else $t0"/>
        <xsl:variable name="HH" select="substring($t,1,2)"/>
        <xsl:variable name="MM" select="substring($t,3,2)"/>
        <xsl:variable name="SS" select="substring($t,5,2)"/>

        <xsl:sequence select="concat($yyyy,'-',$mm,'-',$dd,'T',$HH,':',$MM,':',$SS,'Z')"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:function>

  <!-- BestBefore: VFDAT -> yyyy-MM-ddT00:00:00Z, if 00000000 => null -->
  <xsl:function name="f:sap-date-to-iso-midnightz" as="xs:string?" xmlns:f="urn:fun">
    <xsl:param name="sapDate" as="xs:string?"/>
    <xsl:variable name="d" select="normalize-space(string($sapDate))"/>
    <xsl:choose>
      <xsl:when test="$d = '' or $d = '00000000'">
        <xsl:sequence select="()"/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:sequence select="concat(substring($d,1,4),'-',substring($d,5,2),'-',substring($d,7,2),'T00:00:00Z')"/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:function>

  <!-- Get classification AUSP1 by ATNAM -->
  <xsl:function name="f:claf" as="xs:string?" xmlns:f="urn:fun">
    <xsl:param name="ctx" as="element()"/>
    <xsl:param name="name" as="xs:string"/>
    <xsl:sequence select="($ctx/ZMATMAS_CLAF[ATNAM = $name]/AUSP1)[1]"/>
  </xsl:function>

  <!-- Determine order type: In when BETYP='I', Out when BETYP='O' else In -->
  <xsl:function name="f:order-type" as="xs:string" xmlns:f="urn:fun">
    <xsl:param name="betyp" as="xs:string?"/>
    <xsl:variable name="b" select="upper-case(normalize-space(string($betyp)))"/>
    <xsl:sequence select="if ($b = 'O') then 'Out' else 'In'"/>
  </xsl:function>

  <!-- Quality mapping:
       - If BESTQ empty => "A"
       - Else keep original BESTQ (e.g., 'Q', 'S', ...)
  -->
  <xsl:function name="f:quality" as="xs:string" xmlns:f="urn:fun">
    <xsl:param name="bestq" as="xs:string?"/>
    <xsl:variable name="b" select="normalize-space(string($bestq))"/>
    <xsl:sequence select="if ($b = '') then 'A' else $b"/>
  </xsl:function>

  <!-- ========== Main ========== -->
  <xsl:template match="/">
    <xsl:variable name="H" select="/ZWMTOID01_EWMS/IDOC/E1LTORH"/>
    <xsl:variable name="items" select="$H/E1LTORI"/>

    <!-- Header fields -->
    <xsl:variable name="terminal" select="normalize-space(string($H/LZNUM))"/>
    <xsl:variable name="priorityStr" select="normalize-space(string($H/TAPRI))"/>
    <xsl:variable name="priorityJson" select="if ($priorityStr = '') then 'null' else string(number($priorityStr))"/>

    <!-- In the excel: "orderLineCount" comes from Z1LTORI/PAL_COUNT (Number of pallets).
         But Z1LTORI is under E1LTORI (item). If it differs per item, we take sum.
         If missing everywhere, fallback to count(items).
    -->
    <xsl:variable name="palCounts" select="$items/Z1LTORI/PAL_COUNT[normalize-space(.) != '']"/>
    <xsl:variable name="orderLineCount"
      select="if (exists($palCounts))
              then sum(for $p in $palCounts return number(normalize-space(string($p))))
              else count($items)"/>

    <!-- due from (PLDAT + PZEIT) in excel, but not in your XSD snippet.
         We keep due=null unless those fields exist in the incoming XML anyway.
    -->
    <xsl:variable name="dueIso" select="f:sap-dt-to-isoz($H/PLDAT, $H/PZEIT)"/>

    <!-- id = concat(BETYP,'-',BENUM) -->
    <xsl:variable name="idVal" select="concat(normalize-space(string($H/BETYP)),'-',normalize-space(string($H/BENUM)))"/>

    <!-- open: excel shows fixed true, but your expected sample is false.
         I will follow your expected output sample: open=false.
         If you want excel fixed value, change to true.
    -->
    <xsl:text>{</xsl:text>

    <xsl:text>"terminal":</xsl:text><xsl:value-of select="f:q($terminal)"/><xsl:text>,</xsl:text>

    <xsl:text>"priority":</xsl:text><xsl:value-of select="$priorityJson"/><xsl:text>,</xsl:text>

    <xsl:text>"orderLineCount":</xsl:text><xsl:value-of select="$orderLineCount"/><xsl:text>,</xsl:text>

    <xsl:text>"open":false,</xsl:text>

    <xsl:text>"barcode":null,</xsl:text>
    <xsl:text>"customProperties":null,</xsl:text>
    <xsl:text>"storageProfile":null,</xsl:text>
    <xsl:text>"id":</xsl:text><xsl:value-of select="f:null-or-q($idVal)"/><xsl:text>,</xsl:text>

    <xsl:text>"type":</xsl:text><xsl:value-of select="f:q(f:order-type($H/BETYP))"/><xsl:text>,</xsl:text>

    <xsl:text>"due":</xsl:text>
    <xsl:value-of select="if (exists($dueIso)) then f:q($dueIso) else 'null'"/>
    <xsl:text>,</xsl:text>

    <xsl:text>"orderLines":[</xsl:text>

    <xsl:for-each select="$items">
      <xsl:variable name="I" select="."/>
      <xsl:if test="position() gt 1"><xsl:text>,</xsl:text></xsl:if>

      <!-- orderline id: 'TO-' + TANUM -->
      <xsl:variable name="toId" select="concat('TO-', normalize-space(string($H/TANUM)))"/>

      <!-- handlingUnitId = NLENR -->
      <xsl:variable name="handlingUnitId" select="normalize-space(string($I/NLENR))"/>

      <!-- gate = LGTOR (Excel says E1LTORH-LGTOR but in XSD it's inside item as LGTOR. We'll take item first, else header. ) -->
      <xsl:variable name="gateVal" select="(normalize-space(string($I/LGTOR)), normalize-space(string($H/LGTOR)))[1]"/>

      <!-- barcode list: from MATNR? Excel shows "barcodes []" but your sample uses "BARCODE-1".
           In your XSD there's no barcode element, so we will map barcodes = [ NLENR ]? That’s wrong.
           Commonly barcode = handling unit barcode; if you have a real barcode field in your XML, tell me.
           For now: take NLENR as barcode if you want something deterministic, else empty array.
           To match your sample, you likely have a BARCODE somewhere in your real XML.
      -->
      <xsl:variable name="barcode1" select="normalize-space(string($I/NLENR))"/>

      <!-- stockId: concat(stripZeros(MATNR), '/', ALTME, '/', CHARG, '/.../EMPTY')
           Your sample ends with "/.../EMPTY". We'll build:
             MATNR/ALTME/CHARG/.../EMPTY
      -->
      <xsl:variable name="matnr" select="f:strip-leading-zeros($I/MATNR)"/>
      <xsl:variable name="altme" select="normalize-space(string($I/ALTME))"/>
      <xsl:variable name="charg" select="normalize-space(string($I/CHARG))"/>

      <xsl:variable name="stockId"
        select="concat($matnr,'/',$altme,'/',$charg,'/.../EMPTY')"/>

      <!-- categories: from Z1MOVU_STCAT/MOV_CRTYP => array of 1 -->
      <xsl:variable name="cat" select="normalize-space(string($I/Z1MOVU_STCAT/MOV_CRTYP))"/>

      <!-- carrierType from LETYP -->
      <xsl:variable name="carrierType" select="normalize-space(string($I/LETYP))"/>

      <!-- quantity: excel says Z1LTORI-VSOLA; in XSD we have VSOLA string.
           We'll output as number if parseable else null.
      -->
      <xsl:variable name="qtyStr" select="normalize-space(string($I/VSOLA))"/>
      <xsl:variable name="qtyJson" select="if ($qtyStr = '') then 'null' else string(number($qtyStr))"/>

      <!-- bestBefore from VFDAT -> yyyy-mm-ddT00:00:00Z or null -->
      <xsl:variable name="bb" select="f:sap-date-to-iso-midnightz($I/VFDAT)"/>

      <!-- dimensions from classification -->
      <xsl:variable name="len" select="f:claf($I, 'PALLET_LENGTH_CM')"/>
      <xsl:variable name="wid" select="f:claf($I, 'PALLET_WIDTH_CM')"/>
      <xsl:variable name="hei" select="f:claf($I, 'PALLET_HEIGHT_CM')"/>

      <xsl:text>{</xsl:text>
      <xsl:text>"handlingUnitId":</xsl:text><xsl:value-of select="f:q($handlingUnitId)"/><xsl:text>,</xsl:text>
      <xsl:text>"gate":</xsl:text><xsl:value-of select="f:q($gateVal)"/><xsl:text>,</xsl:text>
      <xsl:text>"carrierId":null,</xsl:text>
      <xsl:text>"carriers":[],</xsl:text>

      <xsl:text>"barcodes":[</xsl:text>
      <xsl:value-of select="f:q($barcode1)"/>
      <xsl:text>],</xsl:text>

      <xsl:text>"storageProfile":{</xsl:text>
      <xsl:text>"stockId":</xsl:text><xsl:value-of select="f:q($stockId)"/><xsl:text>,</xsl:text>

      <xsl:text>"categories":[</xsl:text>
      <xsl:choose>
        <xsl:when test="$cat != ''">
          <xsl:value-of select="f:q($cat)"/>
        </xsl:when>
        <xsl:otherwise>
          <!-- If no category is provided, keep empty array -->
        </xsl:otherwise>
      </xsl:choose>
      <xsl:text>],</xsl:text>

      <xsl:text>"quality":</xsl:text><xsl:value-of select="f:q(f:quality($I/BESTQ))"/><xsl:text>,</xsl:text>

      <xsl:text>"quantity":</xsl:text><xsl:value-of select="$qtyJson"/><xsl:text>,</xsl:text>

      <xsl:text>"carrierType":</xsl:text><xsl:value-of select="f:null-or-q($carrierType)"/><xsl:text>,</xsl:text>

      <xsl:text>"dimensions":</xsl:text>
      <xsl:choose>
        <xsl:when test="normalize-space(string($len)) != '' or normalize-space(string($wid)) != '' or normalize-space(string($hei)) != ''">
          <xsl:text>{</xsl:text>
          <xsl:text>"length":</xsl:text><xsl:value-of select="f:null-or-q($len)"/><xsl:text>,</xsl:text>
          <xsl:text>"width":</xsl:text><xsl:value-of select="f:null-or-q($wid)"/><xsl:text>,</xsl:text>
          <xsl:text>"height":</xsl:text><xsl:value-of select="f:null-or-q($hei)"/>
          <xsl:text>}</xsl:text>
        </xsl:when>
        <xsl:otherwise>
          <xsl:text>null</xsl:text>
        </xsl:otherwise>
      </xsl:choose>
      <xsl:text>,</xsl:text>

      <xsl:text>"bestBefore":</xsl:text>
      <xsl:value-of select="if (exists($bb)) then f:q($bb) else 'null'"/>
      <xsl:text>,</xsl:text>

      <xsl:text>"partial":false,</xsl:text>
      <xsl:text>"customProperties":null</xsl:text>
      <xsl:text>}</xsl:text><xsl:text>,</xsl:text>

      <xsl:text>"customProperties":null,</xsl:text>
      <xsl:text>"id":null,</xsl:text>
      <xsl:text>"slot":null</xsl:text>
      <xsl:text>}</xsl:text>
    </xsl:for-each>

    <xsl:text>]</xsl:text>
    <xsl:text>}</xsl:text>
  </xsl:template>

</xsl:stylesheet>