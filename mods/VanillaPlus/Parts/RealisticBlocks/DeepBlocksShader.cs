namespace RealisticBlocks
{
    /// <summary>
    /// DeepBlocks.fx in compiled form (tools\compile-shaders.sh), with the header that XNA puts in front of an effect,
    /// packed with Deflate and written as Base64. Made from DeepBlocks.fx; do not edit.
    /// </summary>
    static class DeepBlocksShader
    {
        public const string Code =
            "7Vp9jJ1VWj/vx33vez/me9pOP1gn2YYPS0ixBFloO1M6YEmGtdBet2GbtGOZ2VaHzux0gKqr+15Fgy7KxcW4JfxxJ5YN3u4fJGKsCaHVYIJJyXYjZhvljyFepXVJbQwhxWCvz9f5eO/c" +
            "aWFhVxvf276Zc57znHOe85yv5zy/5/ulS6/drJQ66iv1ix3+Xoa/++CvV2hdudyl6BfAB2S1X9lfKN9n/UXwfWVmbvpRp583fwL95OD7pUOTT7rj2eh9/v2U4Ns5N/MrkwfmD80c5r6w" +
            "m4NOX5rm/opaD/dOHJl0eOrXqFeG775fm9w5c+QQdah5zl2jXgG+XY8fHj/0tYPzLk+vf/V6OL7dM3MHDkpNzbPDv3Z/9898bfvM9Mycy5N8gv62PfbLhyYPz4O4luekf229QIVds5MH" +
            "Hp+emDM8l65Rrwc+GtrYoTl3DvG3PrB8nlMXZfzKxPzk3PjkE5PTln/3tfjHJmfnD1o5ngmuLls/zzVV3T5z+Mj8xOH5Iw7vmWvU74Xv3snpmSelBZyKwN0AHWTNw/fw5PShySneQ8i2" +
            "vo13EL6xQ1NTjx+Z3DY9e3Bi9+TR+cfnJg3/boffl3F8eWbusYlpnB7Nbdt/KkyPA/kfnJyfmKaJWcr/apjexyuR/9DsgxOzevqX1jkfps+GFaaOjMRWMXXW5dLnVjeu+8m0TEXh3R9Z" +
            "3rzThvvznc/9af1fq1xdozz4jOU4hONC2AEDGIOvIfn9kN4L359LPoH0N+A7Ifk6pF+E7yXJn4b0a/B9V/KLkH4nt3Tt7Jp4bHZ6cs7o8eW8lSv+CenR/ynqsQaZZyKrx5chfTyyenwT" +
            "0m9EVo/nId2MrB5j0EeYt3q8GdLr853WvNakXZMfxOnz+HrX5Tsw7nN5q8sPIH0pb3U5COPtja0u74D0xtjqcjekd8ZWl/OQno07nAVWlUaXo8X03X297++bYUGsL1hdjkJ6c8Hqcj+k" +
            "9xasLhNIf6NgdVmH9IsFq8vTkH6t0H7WL12TT5fSd/31rsdZGNh00erxaUg/VbR6fBnSx4tWj29C+o2i1eN5SDeLVo8xKCUstd+BS/V4tpy2fa73vX0SxvxqyerxLKTPlKweL0H6/ZLV" +
            "Yy8Muly2etwI6VvLVo87IT1edu9sq8MusY3a9dUt9mDY4c2yc3ri0GG5kyqH4Yx4dCPxdmqn91O1c7vqW6ad/k/QzsAydQevUpfWldgp907PHPhVMCrXObbXCqk37NRD/qed/NtoWzv5" +
            "UdD5XscAPQrp5538K5A+4+TPQzp0FsYwpDc7+T2QnnfyNUh/z8m/Cemmkw9B+GHHHr4D0jud/KOQTpz8cUifdvKLkP7YyZdBAcOO8jZDeqeTn4Z04uRfhPQrTv4spJuunQobdMixJzdC" +
            "+mMnfxQmZsyxfd6AdM25v3vhbH2n4OgHDoL1zllah/S0cyYMdzn2epc9D/5Y6x94m/B9W1cAno8hf9Cpt7dDvY1Au7XL1tsB6TH43nd4j3eodxRo8069GqSfgW+xA++rQHvF4T0D6Te7" +
            "rA0eOXa8+5QJnHNPtd0FmG7BT9PmacG3WldaL6ntu7fdi9mv+kxDNWJeJWp4N9DKHrYRURtDeHfCd5en31y+GpdG9xJfLsU3SXxYd42aF76niBYCrV99R2gvE80HWlGdFtpZonnwL6L9" +
            "gr/LRENqtyrLQNf52G9M/a73ud87iBakZNlCtHyK9gDRwhTNeX+f8KiNYMnbUv862fIh3Ege/eOf8QOkD+IT7XxL77sTS3k62WknluNrt42X8i21VZbyyHv4hJ4NTTf+FNfx4DhLZo/s" +
            "27RvI4hyYG7myMzU/PDND98yvGN81/jwroMTj07ODW+feWz2EPQ5fOdtm2770p0bN952+52b7roDx3Ol9V9q58P37fL8PfdfaW01a/QUrjmgBXqNVtXwa3ge0Dr3STb0raGT5ymisbw1" +
            "odWd/fA9oX2a+TZzCTK28xp9dCibP/rj6qEMetj1gCtD0GZLtNOutH5ObR9/YPeQ+mn9PhhB1R479vcjHQqB/i7ST3/hd39E5bfs/Q/8O7z32f+ker/w7j/h3+RHD53Dv/tPfuEfR+xY" +
            "nlT37xnfXqIx7qy7Z1uXc76Fju9BdeDtbTsbNW9IvKPDfhtN88YOPe7Qbrmt/Grtqg595KWNQPX2em209HhUx3J79u9M9RU7MvYtkWt53sElci0/BleG+BOOV/udL8GvB36tllIPwVVW" +
            "UD24Ne9DnlV/9YOT8GcE6UWgH33h7dO4TeFG2PbWmTNbkF4i/tFRoN/zwrFjr1cqlVGkl4le+xs07bAMlhW108Xtb4X8KNLgO4X0bqAXf/hnm99/6OgplpD5e4g/ef1Lf/QvW37/6ae3" +
            "aHov0RdHXzi2+nWVfHME/lI7fdz+3WgKYtsz/b9zD9L7mT7y1plnRvr+/Te3PfbPd5KcA0B/68z4qXsaJ0f+5Ovnab0jfZD5T/PYTmNb25C+guXZ8huDt41s2vTtkamp3yN5VgIdZMDx" +
            "QB/jW/c++9tEXwX0TZuOAN+/bd3yhxuhrEz0IWqnPjo1dSPUGR7dtOkvtiJ9NdDf/fXBkb3P/i3oaBTKThP/Gmr/2FYew/jWE40GjWst0L++5Q+o36mpKSg7c2ojmSQ9l4bbDgCke0AP" +
            "O9B9oMdt9J+BrZdD60P11DjtJZ5J+4lv0gGYtHlJh2COcpqO+7inrtOek/addOCkQycdQfqrlA5AhmYtR9uP0ugGqD9CS9ijPNMq9b3EH0H+rPBHbfw+5C/Qh/xwngUetYHjrCQ9VB/H" +
            "Sa7FQElZQbXwvAmwPrshGvU9pv8K8YApXI+Fxwd58ctTez7xcFkIumrWAlMWQlkj4bZjaKMB/bSe476HoKwFtBbCMb6n+qifHMkcAb1Sx3HC28sHGwvkukDtYJkHY/bV2WpIz5sy1Bur" +
            "Ib+nnq9ifZgvkskXvYaUb5Bst9CLqFVF/WB9D+TyVaOG/CWQD+xePwBaAPx7pNwDOQP4SiBridqPRW+VOuglyBE/lqv6gNTPQR++8GIZ5JNu03YLnzVhKOmyaiyUoe2cw1+S+Ytg7DAO" +
            "omFfqIsQ0hHpgPOsmybpLif8XQxz0ZpFOfdRWz3A00yiuEllPugcx8l69LA9kEXVy8DPese5VlXuB8srxBNRGfPnqMynuYzZRU0ys86a1ZwZQ4Vkxnye8oryKEce5tCXNOo7grqYBms7" +
            "Kcv6iGAcmL6RrpDmJZxHj/sk+bGNSI1Ru3loa4DqlymNeixAn7G6aPSIZajHAtehPKwf4LF6RH7U4z6qb3XH/CHpBvvXchdEbpRV03EMMeh4AyyYm9AuAbljGntDeHtAxi8Lb0h643RM" +
            "Y8F0gdpQCY4d1v4l1mmZ9Kf3bgHmAPuBs6CK6xbzMO8gf6PeBTyoI5yHCMYE9GokOiqI3lBHRSgvODoqiI6KoqOC6Kjg6Kjg6Kjo6ChHOopBphbJGJJMnuQrKKcZM5wByU1sG/h6HrXu" +
            "kG8D20mBR+0p2EeVurs3u2GM3aIHXJfdvPaf22P2N+9VT/Yd8gS05xtV5O3EdwtcGzwXLTpn+GyjOniO0jmBdUI5J/RZh3W6oA297hXtr6bsE7sPfDkvYTzVsjkDY+kf14Vn1rtv5tyn" +
            "9iLZd7jOIjrXKzK/uI/GaG3pPaDXSUn2XeTMbyTzm5f5jWR+I2d+o6vsgRyvy2pB9Ip5kWchJ/sS71KUtwfOuB4545AvB3zIU5JxeXRGKpHDozquXrDdm9iug/+DxA/2dr0Xxs77kXRD" +
            "uvxZWUtIw/wG9uHRPZKH8ZScc7IkZzjeIznQQy+sJVs/MPXTd89lox88e+1ZW15y1oagq32ke8x/kCjRXYH2PY6hVd+GoSGQ5zONx231/UESQB0tE9Kwjw1ylnikf31e45guLnNPWlnx" +
            "0+tPcX8LJdlfis4Q1klR9lev3GuK92rV1m3Q3u127nrdF6bhTbCg7yVdDjS5d1m+LnouN2Qd8BzgGizKeYT1cQ3i2IvOXZYDPRTxzgDd9JM7v0fsmiadTy6PLzxFsAOY5xzo/lyi9VkC" +
            "Hq1f5MGyDbLWPDrjmiB3pd4Ha+MR2ese3VdNWm/tutO2j0f3NK5fHvt6WiN5qqvtpRzd7U2a+z5oK+I7NvB4LnFvyR7AsbcWYulL+k9isfE8aYdlZhuPv1Y1Z3hU0k9nJbbHee7LR9uM" +
            "zjXm7YeyCvC2JB9SHj9u36c0vOPqg3LWMa1BdNtfRcvh457VtqDn7FW3PZijhX7TXrf0V6vz2clzB2ep1MmDzDiHHxnbB2kR9cnzyWsxT3agoraaNAd5pskc9NMc5I0uY7FbmolvdE33" +
            "QKLby5HuW1Xkw/ZKQIO2a7o+nyt63cdkG62QMxptLrzDVsB5uELGr3l8uQt8xzaHtUV70ze2Ou/NstxXgzCfA2LXl83e9PS+lr3pGdtat9Mnc+3DPhyEPpW6XOP7IiL5fSnj/des8v3C" +
            "+RVQd4Xs44jeINTeQiTrj8+hC8TnyxkfqxzwfQjvhrcTlh/vlgugi/O0PsrO3oa3F8jO+1brHOd6Laz/tXC3aFpE67eZuDqD94W5T9GWxvQe0THofQHvPtR1P8EZWu9UZ4H1gXy0bmuh" +
            "8GCdlTCWlbI2fdJ9y9jxqAN4MyVD6mx9SF2uaztf7+UYZA1kf66nMydPdmZMb5Mhc2YNy1silLZ1eSDlPuWpvKrfC3h3hiRHK9H5iGwM3ofCT3n95sD8KhjLKmlD03LSRkiyN0ybOXqr" +
            "NWittfNrmXF/aZlxTwWyp/S7Esqr9o2j35UsY0D2GEFHsmd8aY9tCJ13ZdY0LbOicTfMWzQgG6NpbK+AZFJmDLaPiqnv09rQMrFe4Uyr2bdyy+wjJW/AwPB3UzmeV7xuumH8tTr3oe2/" +
            "vLzlPnL00qBx5URvPM5G3R33alh7q4HHvTNKstf0vboS6qw0+u0WO5FlCWn9fYTn6XOrZN8jT0DnWKWm5YUzDdI1I6+idiqpMSmq06gF8l4L6A2pzxa9L1Si392cb0p9lkPxOS51huhs" +
            "Lcn+C6QN35y3nHfvGl/2pE+2K+81fdfq/Yqy8buf+85R30jHfDPReuG+mLZHaGzzN0nP+kzH/BqnLexvLder6raQfzXNnau/prOGOA823wLPXTfqluZAtdUpqv2Sz4v/5qNE+zYCKj8n" +
            "809jhH5bdf3eVrR/lciieVrEZ20EXosFoW9grA/q9sE48TxtOf4dfvPbPWfvGNXmSxqQ9eX6jtLllbp7Jzn3lTkfLG9DznVcmzUYG69DFVudeLIOVcxnPfp6XSxS+/teRlw3uNK60tpv" +
            "cJ4dHtMiB4vchpg62ftdHCuMuDo7S4HWnaJ9XzEmiD7Hd+B7H75bPcb6XNrtnsUPNO3niVZOtefGHF8LI2qLp3XCo0+cCAj5DJet+2l/FOPNAeU2nPqJHx94u9J6xMHdbjTzsU9wN8/B" +
            "3fayD9fM6WYc+zVwsPbfZ8XFejpgYTrd00a70uonXCz+ZKod3bTpHwSHWlyCb11p9RAuJXE+O/0O+JLXhnts7oB7MJ5AC/wU7ArELLZbPCHRmMSW4g+/uFn7+9E3b3tJjL+/miT3MLbB" +
            "P+vvJ9zjlEtfzXR43raA/5tYx8UrlLQzovGHNUS/AvnfQhr2QzjGOqAfn91yCvGFk1/IjUxNfXdE4wMoz18++N7dD/z1h3cfuOkJ4r/BwTfeOjM+ouUf4PGOOH07eEjijveUg4ecsrq7" +
            "Om7AZ1LPoubxTBrtUp324QzWafTl5hc1tgD3yiIfFTHcEZUFX85/sIXriBEUjD+fMIF6wbyl6C0o+ZDyvsnH+tyv++Y+aVa7pNyXt2Te5PktGZq8T/mcyfPbN5I8rMBFfkvpvL/I94rO" +
            "h5Qvmny8KO8jsWdieW80k7yMXdm7fFHeRfodVes39hvzDYlvwhP7zL4vyQao2vcw2VEL2EaXGXer1mvuSLYz8G5mOwjrhdQOvvvxbT4gvijPvGPpjV/FfM68FRv0xtb+cyj/Vlf6HVnl" +
            "twf7B9inXql2ie3jkS2njEzcXmuhTQ/Uh/ZPBOoijO1C3TNv1oDmaLV5vweLmB8Sv4+8/Y0utS+gT+T2BAey799K1RNbXMZMMuk3kpYB7SPP+J9YhjWmjzLIMOb00Xm+ylaeKvvC7JiV" +
            "8cXGmp/m9Ta2J15RhKVY/jXGv8D2z6D6b7Ah/07ehgHMNfmpxS79wbd6h8/SVSzvh8VAsDd+h3G+W9YtvA9Ip1KO87k4MPyhXOW6DvN0q6b4BzFfEX9IXrcFtmO6rkdvKqRV6hLWR/xr" +
            "xf5UZH/+K9mM63gMZLfh+bM25VNQyQ0w5zeY90XaZvNNvmVsNJ98tUrwocKi9d9x++tM+56031i4wa4z9DHWVhkbMJKz6az0Fy5yf4x9wP5YVKIPOCMX0c+o7TfVFku2e1DHkv2psRe+" +
            "KLFkJcd+wzity8rGZYUYsw7feieW7C5pdIdn43k030NOLNl+4Zt14saeFtp3nLixV4R22okbe1toTSde7X3p42PP2jO635wTI6Zpfb6NLdK0/7W4sf8nMWF470fLxInkU3EiCcWKID2m" +
            "OIszW9xYER1vgjEjTqzIVh1vouNGJFbklI436RQnUl4mTqRrmTiR7mXiOHqWiePoXSaOo8+J18CYDIwlsfbb0viOgbb4FIwt0faVG4Oi4zKu1ziOq8VuRB1iN6KrxG5EHWI3ok8RuxG1" +
            "xW5EHWI38gbv4bd8DLalbZ98hYKBxdTGgNg64hOrOj48spG6O8R9pGNC2Cel7bt0TEjs3PseYmAmJgRjQDySTwnm0W/uqoDwspfIDh4g304P+TJ8KWO/RlPsvXLCd7VCX0Nd01BeqLvg" +
            "mTvN1zTxT9l6HA+Cd3iZ5ph9Ljre4iL0dVHuMMJgjd/aF7+1b32K1aLxW7EdgrrQfiTGJhpUbz353/Pit9Qyj4HeKvVAjVXZF5sXHIVjWdBOigRb4HlgjDomLAnlw1iUNEbtEwZP4ew0" +
            "57yOeA3kxQ6ODaYY4xxJDEgsPjdeAzofij3rM668UGzzk8ewJhkDCMiPJnyg24DiT2Lj2w70PJo4kVBiHDg2wOo6pPVgY1kC8qM3Etdnj3hCQezNkHzM6ZicUPxaNkaH7Dy9x8TXHZHO" +
            "cupsVedDx38Zk8zY1gWJWShbnxSdMy0Tw1EUbD9HsVCVVCwLY4dsY3NsyvPiT7dxGrHg+DpOw3fiNALCYm2cBqwXE6eRF/6C4MpFR3eMt9P4qwWD1XFMhpa14MShYGyOG8tSIF1pf2sE" +
            "Ml4WXpR3TOixsflyjn82krbduJYCYehNc64VoU/GL1oU11IkPSrSX1Fs0ZDwl8tIJ7/tAOG4Ec0R6qsE4y9SjFRLcOWI9FUCu9Q3+bOEFWt9FSmGjvVVcvSVE7wjxzIJBsb5Ip/HZswl" +
            "J65Fz2m7HjWWXiCcrFJ392mJ9g3rIaD2bFwLx6MQrlNXqXWP+79VLUlcSzvfLWRpNgh/Tce10NupHskZ7bedGRyrp9/eZTlHxhKdD+me0ucxzWtVr/eQ40Ik7Zu1r+NaQpExTGFWjaQs" +
            "51pMd+tFWgcYkzUgsRmxie3iteab2C4+VwryFo3lXImd+Y3lXOm0H0Ijv47TC7U8C6ETu4fyurF7oez3UOIZGMtTlOd2farj6iUna0THtSA/x2hUTFwXzhXWsTEgrEMd16KcsyHg+4rO" +
            "3CK/u2nsXU5cS4HWN9fXsRmexFWxHEO0HrthbN3mvWfWgTOvLIdeJ9DWQkg2RyOxb9CKjhMxvoaCg69qewDfnD3mnWrf97ye+M7VuJS+J/S9EFKMU8XE2YROnE0scTZdEmcTmzgbnod9" +
            "woNnhRtng7QoFWdToXuWfRc5kOdDsWFyFAcSqLdlD6Ks50m2QhuWX0zFitg7tyC+oS4TZ4M6SmP5hTYsX/clmMuCxewsDsM2BMlH8kg8Aa2RkM7mp+T+CASfvijnk71nA4o3snE2IcXZ" +
            "VMx+cnl0nE2B/BMVgwF7EnNRkLTWtxtjw/cc6rdh7GcdY1M09rDVW97Yw26MjSIbKkjF2PSRHJHxjbF9lRN7K3R4PeENTb7fYMi+iXGpGHvOjYux+UZi/YG+lDdScTMYs9ZrfFNlitvs" +
            "V2Ogu6bE5nA7w45NbttkX6Yv2Lu23zxjb/dxjJ7B3hlbKzpxOq4PiH027yVe2/rRsT46r2V2eXzHb+QJNh5LH4Ho2Hf01GtkGCR5e40Pk8eLMSkYZ6XnxY2p0fMSOnGfPVC/x5y9eR1z" +
            "bDDakPHt53qNLWdotdBivTU3ToCx3YbgxBbXRQzXrotQ3h46ZnkocX3ASuKFcg7Gr3FTX+TUuLQvMkm8utRh/Qyk9N1wsNRB0qct17GnKknnG87b9D34zqdwfU/jqSxD3cWZFcWoMDas" +
            "efIyZotVD5E/V2PF2qcbOfFlubT/NpXvM/LzGm8vH+T3W+rNKGmzni1vpa73N+IbvvaVxnmZj6b4IhkrxvrtvsYMK86w4gwrzrDiDCvOsOIMK86w4gwr/r+PFXsZVpxhxRlWnGHFGVac" +
            "YcUZVpxhxRlWnGHFGVacYcUZVpxhxRlWnGHFGVacYcUZVpxhxZ8DVuxlWHGGFWdYcYYVZ1hxhhVnWHGGFWdY8XWFFasMK86w4gwrzrDiDCvOsOIMK86w4gwrzrDiDCvOsOIMK86w4gwr" +
            "zrDiDCvOsOIMK86w4s8BK1YZVpxhxRlWnGHFGVacYcUZVpxhxRlWfF1hxWi3rW2747rRXiM4c/fk0fnH5ybFvlvTxtePeOXk/MT0+FLe1R14LWaZ5h1q413RjpdaduJf1ca/cglumm5/" +
            "ZRv/YBu2q7n/Bw==";
    }
}
