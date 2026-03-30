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


  <xsl:template match="/">
    <xsl:variable name="doc" select="if (/ZWMTOID01_EWMS) then /ZWMTOID01_EWMS/IDOC else /IDOC"/>
    <xsl:variable name="hdr" select="$doc/E1LTORH"/>
    
    <xsl:variable name="line" select="$hdr/E1LTORI[1]"/>

    <xsl:variable name="xmloutput">
      <map>
       
        <string key="id">{"TO-" || $hdr/TANUM || "-" || $line/TAPOS}</string>

        <null key="slot"/>

      
        <string key="handlingUnitId">{$line/NLENR}</string>

       
        <string key="gate">{$line/LGTOR}</string>

        
        <string key="carrierId"></string>

        
        <array key="carriers"/>

        
        <array key="barcodes"/>

        
        <map key="storageProfile">

          
          <string key="stockId">{
            replace($line/MATNR, '^0+', '') || "-" || $line/ALTME || "-" || $line/CHARG
          }</string>

          <array key="categories">
            <xsl:if test="$line/Z1MOVU_STCAT/MOV_STCAT">
              <string>{$line/Z1MOVU_STCAT/MOV_STCAT}</string>
            </xsl:if>
          </array>

        
          <string key="quality">{$line/BESTQ}</string>

        
          <string key="quantity">{$line/NSOLA}</string>

         
          <string key="carrierType">{$line/Z1MOVU_STCAT/MOV_CRTYP}</string>

         
          <map key="dimensions">
            <string key="length">{$line/ZMATMAS_CLAF[ATNAM='PALLET_LENGTH_CM']/AUSP1}</string>
            <string key="width">{$line/ZMATMAS_CLAF[ATNAM='PALLET_WIDTH_CM']/AUSP1}</string>
            <string key="height">{$line/ZMATMAS_CLAF[ATNAM='PALLET_HEIGHT_CM']/AUSP1}</string>
            <string key="weight">{$line/Z1LTORI/NTGEW}</string>
          </map>

         
          <string key="bestBefore">{
            if (normalize-space($line/VFDAT) != '' and $line/VFDAT != '00000000') then
              concat(substring($line/VFDAT,1,4), '-', substring($line/VFDAT,5,2), '-', substring($line/VFDAT,7,2), 'T00:00:00Z')
            else
              ''
          }</string>

          <string key="partial">false</string>
        </map>
        <boolean key="open">true</boolean>
      
        <string key="barcode"></string>
        
        <map key="customProperties">
          <string key="sourceapp">SAP</string>
        </map>

        
        <string key="pallets">{$line/Z1LTORI/PAL_COUNT}</string>

      </map>
    </xsl:variable>

    <xsl:value-of select="xml-to-json($xmloutput, map{'indent': true()})"/>
  </xsl:template>

</xsl:stylesheet>