<xsl:stylesheet
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns="http://www.w3.org/2005/xpath-functions"
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  xmlns:dm="http://azure.workflow.datamapper"
  exclude-result-prefixes="xs dm"
  version="3.0"
  expand-text="yes">

  <xsl:output method="text" indent="yes" media-type="text/json" omit-xml-declaration="yes"/>

  <xsl:function name="dm:nz" as="xs:string">
    <xsl:param name="v"/>
    <xsl:variable name="t" select="replace(string($v),'^0+','')"/>
    <xsl:sequence select="if ($t!='') then $t else '0'"/>
  </xsl:function>

  <xsl:function name="dm:bestBeforeNode" as="element()">
    <xsl:param name="d"/>
    <xsl:variable name="dd" select="normalize-space($d)"/>
    <xsl:choose>
      <xsl:when test="$dd='' or $dd='00000000'">
        <null key="bestBefore"/>
      </xsl:when>
      <xsl:otherwise>
        <string key="bestBefore">{substring($dd,1,4) || '-' || substring($dd,5,2) || '-' || substring($dd,7,2) || 'T00:00:00Z' }</string>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:function>

  <xsl:template match="/">
    <xsl:variable name="tree">
      <xsl:apply-templates select="." mode="map"/>
    </xsl:variable>
    <xsl:value-of select="xml-to-json($tree, map{'indent': true()})"/>
  </xsl:template>

  <xsl:template match="/" mode="map">
    <xsl:variable name="hdr" select="/ZWMTOID01_EWMS/IDOC/E1LTORH"/>

    
    <map>
      <string key="terminal">{ normalize-space($hdr/LZNUM) }</string>

    
      <string key="type">{
        if (normalize-space($hdr/BETYP)='I') then 'In'
        else if (normalize-space($hdr/BETYP)='O') then 'Out'
        else 'In'
      }</string>

    
      <null key="id"/>

          <null key="due"/>

    
      <xsl:variable name="pri" select="normalize-space($hdr/TAPRI)"/>
      <xsl:choose>
        <xsl:when test="$pri=''">
          <null key="priority"/>
        </xsl:when>
        <xsl:otherwise>
          <number key="priority">{ number($pri) }</number>
        </xsl:otherwise>
      </xsl:choose>

      <number key="orderLineCount">{ count($hdr/E1LTORI) }</number>

      <boolean key="open">false</boolean>

      <null key="barcode"/>

   
      <null key="storageProfile"/>

      <map key="customProperties">
        <string key="sourceapp">SAP</string>
        <string key="sapOrderId">{ normalize-space($hdr/BETYP) || '-' || normalize-space($hdr/BENUM) }</string>
      </map>

      <array key="orderLines">
        <xsl:for-each select="$hdr/E1LTORI">
          <xsl:variable name="mat"   select="normalize-space(MATNR)"/>
          <xsl:variable name="altme" select="if (normalize-space(Z1LTORI/ALTME)!='') then normalize-space(Z1LTORI/ALTME) else normalize-space(MEINS)"/>
          <xsl:variable name="charg" select="normalize-space(CHARG)"/>
          <xsl:variable name="mov"   select="normalize-space(Z1MOVU_STCAT/MOV_CRTYP)"/>
          <xsl:variable name="bb"    select="if (normalize-space(VFDAT)!='') then normalize-space(VFDAT) else normalize-space(Z1MCH1A/VFDAT)"/>
          <xsl:variable name="qty"   select="normalize-space(Z1LTORI/VSOLA)"/>

          <map>
           
            <null key="id"/>
            <null key="slot"/>

            <string key="handlingUnitId">{ normalize-space(NLENR) }</string>
            <string key="gate">{ normalize-space($hdr/LGTOR) }</string>

            <null key="carrierId"/>
            <array key="carriers"/>

          
            <array key="barcodes"/>

            <map key="storageProfile">
              <string key="stockId">{ dm:nz($mat) || '-' || $altme || '-' || $charg }</string>

              <array key="categories">
                <xsl:if test="$mov!=''">
                  <string>{ $mov }</string>
                </xsl:if>
              </array>

              <string key="quality">{ normalize-space(BESTQ) }</string>

              <xsl:choose>
                <xsl:when test="$qty=''">
                  <null key="quantity"/>
                </xsl:when>
                <xsl:otherwise>
                  <number key="quantity">{ number($qty) }</number>
                </xsl:otherwise>
              </xsl:choose>

             
              <xsl:choose>
                <xsl:when test="$mov=''">
                  <null key="carrierType"/>
                </xsl:when>
                <xsl:otherwise>
                  <string key="carrierType">{ $mov }</string>
                </xsl:otherwise>
              </xsl:choose>

              
              <map key="dimensions">
                <string key="length">{ normalize-space(ZMATMAS_CLAF[ATNAM='PALLET_LENGTH_CM']/AUSP1) }</string>
                <string key="width">{ normalize-space(ZMATMAS_CLAF[ATNAM='PALLET_WIDTH_CM']/AUSP1) }</string>
                <string key="height">{ normalize-space(ZMATMAS_CLAF[ATNAM='PALLET_HEIGHT_CM']/AUSP1) }</string>
                <string key="weight">{ normalize-space(Z1LTORI/BRGEW) }</string>
              </map>

              <xsl:copy-of select="dm:bestBeforeNode($bb)"/>

            
              <boolean key="partial">false</boolean>

              <null key="customProperties"/>
            </map>

            <null key="customProperties"/>
          </map>
        </xsl:for-each>
      </array>
    </map>
  </xsl:template>
</xsl:stylesheet>