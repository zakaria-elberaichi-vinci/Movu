<xsl:stylesheet
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:math="http://www.w3.org/2005/xpath-functions/math"
  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
  xmlns:dm="http://azure.workflow.datamapper"
  xmlns:ef="http://azure.workflow.datamapper.extensions"
  xmlns="http://www.w3.org/2005/xpath-functions"
  exclude-result-prefixes="xsl xs math dm ef xsi"
  version="3.0"
  expand-text="yes">

  <xsl:output indent="yes" media-type="text/json" method="text" omit-xml-declaration="yes"/>
  <xsl:strip-space elements="*"/>

  <xsl:template match="/">
    
    <xsl:variable name="doc" select="if (/ZWMTOID01_EWMS) then /ZWMTOID01_EWMS/IDOC else /IDOC"/>
    <xsl:variable name="hdr" select="$doc/E1LTORH"/>
    <xsl:variable name="lines" select="$hdr/E1LTORI"/>

  
    <xsl:variable name="orderId" as="xs:string?">
      <xsl:variable name="bety" select="normalize-space(string($hdr/BETYP))"/>
      <xsl:variable name="lznu" select="normalize-space(string($hdr/LZNUM))"/>
      <xsl:sequence select="if ($bety != '' and $lznu != '') then concat($bety, '-', $lznu) else ()"/>
    </xsl:variable>

   
    <xsl:variable name="orderType" as="xs:string">
      <xsl:variable name="bety" select="upper-case(normalize-space(string($hdr/BETYP)))"/>
      <xsl:sequence select="if ($bety = 'O') then 'Out' else 'In'"/>
    </xsl:variable>

  
    <xsl:variable name="dueValue" as="xs:string?">
      <xsl:choose>
        <xsl:when test="normalize-space(string($hdr/PLDAT)) != '' and normalize-space(string($hdr/PLDAT)) != '00000000'">
          <xsl:variable name="t"
            select="if (normalize-space(string($hdr/PZEIT)) != '')
                    then format-number(number($hdr/PZEIT), '000000')
                    else '000000'"/>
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

    
    <xsl:variable name="palSum"
      select="sum(
                for $p in $lines/Z1LTORI/PAL_COUNT
                return if (normalize-space(string($p)) != '') then number($p) else 0
              )"/>
    <xsl:variable name="orderLineCount" select="if ($palSum gt 0) then $palSum else count($lines)"/>

   
    <xsl:variable name="terminalValue" as="xs:string?">
      <xsl:variable name="r" select="normalize-space(string($hdr/REFNR))"/>
      <xsl:variable name="l" select="normalize-space(string($hdr/LZNUM))"/>
      <xsl:sequence select="if ($r != '') then $r else if ($l != '') then $l else ()"/>
    </xsl:variable>

    
    <xsl:variable name="priorityValue" as="xs:decimal?">
      <xsl:variable name="p" select="normalize-space(string($hdr/TAPRI))"/>
      <xsl:sequence select="if ($p != '') then xs:decimal($p) else ()"/>
    </xsl:variable>

   
    <xsl:variable name="gateHdr" select="normalize-space(string($hdr/LGTOR))"/>

    <xsl:variable name="xmloutput">
      <map>
    

        <xsl:choose>
          <xsl:when test="exists($terminalValue)">
            <string key="terminal">{$terminalValue}</string>
          </xsl:when>
          <xsl:otherwise>
            <null key="terminal"/>
          </xsl:otherwise>
        </xsl:choose>

        
        <null key="typeId"/>
        <boolean key="released">true</boolean>

        <xsl:choose>
          <xsl:when test="exists($priorityValue)">
            <number key="priority">{$priorityValue}</number>
          </xsl:when>
          <xsl:otherwise>
            <null key="priority"/>
          </xsl:otherwise>
        </xsl:choose>

        <number key="orderLineCount">{$orderLineCount}</number>
        <boolean key="open">true</boolean>
        <null key="barcode"/>

       
        <map key="customProperties">
          <string key="sourceapp">SAP</string>
        </map>

        
        <null key="storageProfile"/>

        <xsl:choose>
          <xsl:when test="exists($orderId)">
            <string key="id">{$orderId}</string>
          </xsl:when>
          <xsl:otherwise>
            <null key="id"/>
          </xsl:otherwise>
        </xsl:choose>

        <string key="type">{$orderType}</string>

        <xsl:choose>
          <xsl:when test="exists($dueValue)">
            <string key="due">{$dueValue}</string>
          </xsl:when>
          <xsl:otherwise>
            <null key="due"/>
          </xsl:otherwise>
        </xsl:choose>

       
        <null key="orderDemands"/>

        <array key="orderLines">
          <xsl:for-each select="$lines">
            <xsl:variable name="line" select="."/>
            <xsl:variable name="toId" select="concat('TO-', normalize-space(string($hdr/TANUM)))"/>

           
            <xsl:variable name="len" select="normalize-space(string(($line/ZMATMAS_CLAF[ATNAM='PALLET_LENGTH_CM']/AUSP1)[1]))"/>
            <xsl:variable name="wid" select="normalize-space(string(($line/ZMATMAS_CLAF[ATNAM='PALLET_WIDTH_CM']/AUSP1)[1]))"/>
            <xsl:variable name="hei" select="normalize-space(string(($line/ZMATMAS_CLAF[ATNAM='PALLET_HEIGHT_CM']/AUSP1)[1]))"/>

            <xsl:variable name="huId" as="xs:string?">
              <xsl:choose>
                <xsl:when test="$orderType = 'Out'">
                  <xsl:variable name="v" select="normalize-space(string($line/VLENR))"/>
                  <xsl:sequence select="if ($v != '') then $v else ()"/>
                </xsl:when>
                <xsl:otherwise>
                  <xsl:variable name="n" select="normalize-space(string($line/NLENR))"/>
                  <xsl:sequence select="if ($n != '') then $n else ()"/>
                </xsl:otherwise>
              </xsl:choose>
            </xsl:variable>

            
            <xsl:variable name="gateLine" select="normalize-space(string($line/LGTOR))"/>
            <xsl:variable name="gateValue" as="xs:string?">
              <xsl:sequence select="if ($gateHdr != '') then $gateHdr else if ($gateLine != '') then $gateLine else ()"/>
            </xsl:variable>

            <map>
              <string key="id">{$toId}</string>
              <null key="slot"/>

              <xsl:choose>
                <xsl:when test="exists($huId)">
                  <string key="handlingUnitId">{$huId}</string>
                </xsl:when>
                <xsl:otherwise>
                  <null key="handlingUnitId"/>
                </xsl:otherwise>
              </xsl:choose>

              <xsl:choose>
                <xsl:when test="exists($gateValue)">
                  <string key="gate">{$gateValue}</string>
                </xsl:when>
                <xsl:otherwise>
                  <null key="gate"/>
                </xsl:otherwise>
              </xsl:choose>

              <null key="carrierId"/>
              <array key="carriers"/>
              <array key="barcodes"/>

             
              <xsl:choose>
                <xsl:when test="$orderType = 'Out' and normalize-space(string($line/VLENR)) != ''">
                  <null key="storageProfile"/>
                </xsl:when>
                <xsl:otherwise>
                  <map key="storageProfile">
                    
                    <string key="stockId">{
                      replace(normalize-space(string($line/MATNR)), '^0+', '')
                      || '/'
                      || normalize-space(string($line/Z1LTORI/ALTME))
                      || '/'
                      || normalize-space(string($line/CHARG))
                    }</string>

                   
                    <array key="categories">
                      <xsl:for-each select="$line/Z1MOVU_STCAT[normalize-space(string(MOV_STCAT)) != '']">
                        <string>{normalize-space(string(MOV_STCAT))}</string>
                      </xsl:for-each>
                    </array>

                    
                    <string key="quality">{
                      if (normalize-space(string($line/BESTQ)) = '') then 'A' else normalize-space(string($line/BESTQ))
                    }</string>

                   
                    <xsl:choose>
                      <xsl:when test="normalize-space(string($line/Z1LTORI/VSOLA)) != ''">
                        <number key="quantity">{number($line/Z1LTORI/VSOLA)}</number>
                      </xsl:when>
                      <xsl:otherwise>
                        <null key="quantity"/>
                      </xsl:otherwise>
                    </xsl:choose>

                    
                    <xsl:choose>
                      <xsl:when test="normalize-space(string(($line/Z1MOVU_STCAT/MOV_CRTYP)[1])) != ''">
                        <string key="carrierType">{normalize-space(string(($line/Z1MOVU_STCAT/MOV_CRTYP)[1]))}</string>
                      </xsl:when>
                      <xsl:otherwise>
                        <null key="carrierType"/>
                      </xsl:otherwise>
                    </xsl:choose>

                    <map key="dimensions">
                      <xsl:choose>
                        <xsl:when test="$len != ''"><number key="length">{number($len)}</number></xsl:when>
                        <xsl:otherwise><null key="length"/></xsl:otherwise>
                      </xsl:choose>
                      <xsl:choose>
                        <xsl:when test="$wid != ''"><number key="width">{number($wid)}</number></xsl:when>
                        <xsl:otherwise><null key="width"/></xsl:otherwise>
                      </xsl:choose>
                      <xsl:choose>
                        <xsl:when test="$hei != ''"><number key="height">{number($hei)}</number></xsl:when>
                        <xsl:otherwise><null key="height"/></xsl:otherwise>
                      </xsl:choose>

                    
                      <xsl:choose>
                        <xsl:when test="normalize-space(string($line/Z1LTORI/BRGEW)) != ''">
                          <number key="weight">{number($line/Z1LTORI/BRGEW)}</number>
                        </xsl:when>
                        <xsl:otherwise>
                          <null key="weight"/>
                        </xsl:otherwise>
                      </xsl:choose>
                    </map>

                    
                    <xsl:choose>
                      <xsl:when test="normalize-space(string($line/VFDAT)) != '' and normalize-space(string($line/VFDAT)) != '00000000'">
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

                   
                    <xsl:choose>
                      <xsl:when test="normalize-space(string(($line/Z1MOVU_STCAT/MOV_CPROP)[1])) != ''">
                        <map key="customProperties">
                          <string key="MOV_CPROP">{normalize-space(string(($line/Z1MOVU_STCAT/MOV_CPROP)[1]))}</string>
                        </map>
                      </xsl:when>
                      <xsl:otherwise>
                        <null key="customProperties"/>
                      </xsl:otherwise>
                    </xsl:choose>
                  </map>
                </xsl:otherwise>
              </xsl:choose>

              <null key="customProperties"/>
            </map>
          </xsl:for-each>
        </array>
      </map>
    </xsl:variable>

    <xsl:value-of select="xml-to-json($xmloutput, map{'indent': true()})"/>
  </xsl:template>

</xsl:stylesheet>