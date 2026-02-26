<xsl:stylesheet
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:math="http://www.w3.org/2005/xpath-functions/math"
  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
  xmlns:dm="http://azure.workflow.datamapper"
  xmlns:ef="http://azure.workflow.datamapper.extensions"
  xmlns="http://www.w3.org/2005/xpath-functions"
  exclude-result-prefixes="xsl xs math dm ef"
  version="3.0"
  expand-text="yes">

  <xsl:output indent="yes" media-type="text/json" method="text" omit-xml-declaration="yes"/>
  <xsl:strip-space elements="*"/>

  <xsl:template match="/">
    <xsl:variable name="doc" select="if (/ZWMTOID01_EWMS) then /ZWMTOID01_EWMS/IDOC else /IDOC"/>
    <xsl:variable name="hdr" select="$doc/E1LTORH"/>
    <xsl:variable name="lines" select="$hdr/E1LTORI"/>

   
    <xsl:variable name="dueValue" as="xs:string?">
      <xsl:choose>
        <xsl:when test="normalize-space(string($hdr/PLDAT)) != '' and $hdr/PLDAT != '00000000'">
          <xsl:variable name="t" select="if (normalize-space(string($hdr/PZEIT)) != '') then format-number(number($hdr/PZEIT), '000000') else '000000'"/>
          <xsl:sequence select="
            concat(
              substring(string($hdr/PLDAT),1,4), '-', substring(string($hdr/PLDAT),5,2), '-', substring(string($hdr/PLDAT),7,2),
              'T', substring($t,1,2), ':', substring($t,3,2), ':', substring($t,5,2),
              'Z'
            )
          "/>
        </xsl:when>
        <xsl:otherwise>
          <xsl:sequence select="()"/>
        </xsl:otherwise>
      </xsl:choose>
    </xsl:variable>

     <xsl:variable name="palSum" select="sum(for $p in $lines/Z1LTORI/PAL_COUNT return if (normalize-space(string($p))!='') then number($p) else 0)"/>
    <xsl:variable name="orderLineCount" select="if ($palSum gt 0) then $palSum else count($lines)"/>

    <xsl:variable name="xmloutput">
      <map>
       
        <string key="terminal">{$hdr/LZNUM}</string>

        <null key="priority"/>

        <number key="orderLineCount">{$orderLineCount}</number>

        <boolean key="open">false</boolean>

        <null key="barcode"/>
        <null key="customProperties"/>
        <null key="storageProfile"/>
        <null key="id"/>

        <string key="type">{ if (upper-case(normalize-space(string($hdr/BETYP))) = 'O') then 'Out' else 'In' }</string>

        <xsl:choose>
          <xsl:when test="exists($dueValue)">
            <string key="due">{$dueValue}</string>
          </xsl:when>
          <xsl:otherwise>
            <null key="due"/>
          </xsl:otherwise>
        </xsl:choose>

      
        <array key="orderLines">
          <xsl:for-each select="$lines">
            <xsl:variable name="line" select="."/>
            <map>
              <string key="handlingUnitId">{$line/NLENR}</string>

              <string key="gate">{$hdr/LGTOR}</string>

              <null key="carrierId"/>
              <array key="carriers"/>

              
              <array key="barcodes">
                <string>{$line/NLENR}</string>
              </array>

              <map key="storageProfile">
               
                <string key="stockId">{
                  replace(string($line/MATNR), '^0+', '')
                  || '/'
                  || normalize-space(string($line/Z1LTORI/ALTME))
                  || '/'
                  || normalize-space(string($line/CHARG))
                  || '/.../EMPTY'
                }</string>

                <array key="categories">
                  <xsl:if test="normalize-space(string($line/Z1MOVU_STCAT/MOV_CRTYP)) != ''">
                    <string>{$line/Z1MOVU_STCAT/MOV_CRTYP}</string>
                  </xsl:if>
                </array>

              
                <string key="quality">{
                  if (normalize-space(string($line/BESTQ)) = '') then '' else string($line/BESTQ)
                }</string>

              
                <xsl:choose>
                  <xsl:when test="normalize-space(string($line/Z1LTORI/VSOLA)) != ''">
                    <number key="quantity">{number($line/Z1LTORI/VSOLA)}</number>
                  </xsl:when>
                  <xsl:otherwise>
                    <null key="quantity"/>
                  </xsl:otherwise>
                </xsl:choose>

              
                <string key="carrierType">{$line/LETYP}</string>

                <null key="dimensions"/>

                <xsl:choose>
                  <xsl:when test="normalize-space(string($line/VFDAT)) != '' and $line/VFDAT != '00000000'">
                    <string key="bestBefore">{
                      concat(
                        substring(string($line/VFDAT),1,4), '-', substring(string($line/VFDAT),5,2), '-', substring(string($line/VFDAT),7,2),
                        'T00:00:00Z'
                      )
                    }</string>
                  </xsl:when>
                  <xsl:otherwise>
                    <null key="bestBefore"/>
                  </xsl:otherwise>
                </xsl:choose>

                <boolean key="partial">false</boolean>
                <null key="customProperties"/>
              </map>

              <null key="customProperties"/>
              <null key="id"/>
              <null key="slot"/>
            </map>
          </xsl:for-each>
        </array>
      </map>
    </xsl:variable>

    <xsl:value-of select="xml-to-json($xmloutput, map{'indent': true()})"/>
  </xsl:template>

</xsl:stylesheet>