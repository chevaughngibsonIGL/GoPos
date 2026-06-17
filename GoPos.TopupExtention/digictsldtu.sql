@exec(fct=710&entry=9232);
@exec(fct=720);
@EXEC(exe='GoPosAddon-Desktop.bat uid=@dbHot(CLK,CODE) amt=@dbHot(SAL_REG_FIND,F1101=@dbselect(select max(f1101) from Sal_reg where f1032 = @dbHot(SAL_REG,F1032,#) AND F01='0000000009232'),F65,$) sku=0000000009232');



