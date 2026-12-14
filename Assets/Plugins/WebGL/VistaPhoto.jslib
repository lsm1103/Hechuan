mergeInto(LibraryManager.library,{
  HechuanPhoto:function(data,n,filename,scene,width,height){
    try{
      // 先把数据交给浏览器，再归还游戏内存。预览只使用本页生成的临时地址。
      var image=new Blob([HEAPU8.subarray(data,data+n)],{type:'image/png'});
      window['previewHechuanPhoto'](image,UTF8ToString(filename),UTF8ToString(scene),width,height);
      return 1;
    }catch(err){
      console.warn('留影预览未打开',err);
      return 0;
    }
  },
  HechuanPhotoOpen:function(){
    return document.getElementById('plate').open?1:0;
  }
});
